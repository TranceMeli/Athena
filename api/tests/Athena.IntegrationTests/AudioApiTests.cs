using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Athena.IntegrationTests;

public class AudioApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string?> Code(HttpResponseMessage response) =>
        (await Json(response)).TryGetProperty("code", out var code) ? code.GetString() : null;

    private static object AudioBody(
        string title = "Low Tide",
        string visibility = "draft",
        string? transcript = null,
        string[]? credits = null) => new
        {
            title,
            discipline = "music-audio",
            year = 2025,
            visibility,
            mediaKind = "audio",
            genre = "Ambient",
            credits = credits ?? ["Written by: Ada Okonkwo", "Produced by: Ada Okonkwo"],
            transcript,
        };

    private static async Task<Guid> CreateAudioWork(TestClient client, object? body = null)
    {
        var response = await client.PostAsync("/api/me/works", body ?? AudioBody());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("work").GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> UploadAudio(TestClient client, Guid workId, byte[] data, string name = "track.wav", string type = "audio/wav") =>
        client.PostFileAsync($"/api/me/works/{workId}/audio", "file", name, type, data);

    private string DirectoryOf(string url) =>
        Path.GetDirectoryName(Path.Combine(fixture.MediaDirectory, url["/api/media/".Length..]))!;

    // ---------- Anlegen ----------

    [DatabaseFact]
    public async Task An_audio_work_keeps_genre_credits_and_transcript()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var response = await client.PostAsync("/api/me/works", AudioBody(transcript: "0:00 Waves on wet sand."));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var work = (await Json(response)).GetProperty("work");
        Assert.Equal("Audio", work.GetProperty("mediaKind").GetString());
        Assert.Equal("Ambient", work.GetProperty("genre").GetString());
        Assert.Equal(["Written by: Ada Okonkwo", "Produced by: Ada Okonkwo"], work.GetProperty("credits").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal("0:00 Waves on wet sand.", work.GetProperty("transcript").GetString());
        Assert.Equal(JsonValueKind.Null, work.GetProperty("audio").ValueKind);
    }

    [DatabaseFact]
    public async Task Works_are_images_unless_stated_otherwise()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var response = await client.PostAsync("/api/me/works", new { title = "A picture", discipline = "photography", visibility = "draft" });

        Assert.Equal("Image", (await Json(response)).GetProperty("work").GetProperty("mediaKind").GetString());
    }

    [DatabaseFact]
    public async Task The_kind_cannot_be_changed_later()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var id = await CreateAudioWork(client);

        var response = await client.PutAsync($"/api/me/works/{id}", new { title = "Low Tide", discipline = "music-audio", mediaKind = "image", visibility = "draft" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("mediaKind", out _));
    }

    // ---------- Upload ----------

    [DatabaseFact]
    public async Task A_wav_upload_is_cleaned_served_with_ranges_and_has_a_duration()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var id = await CreateAudioWork(client);

        var response = await UploadAudio(client, id, TestAudio.Wav(seconds: 3));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var audio = await Json(response);
        Assert.Equal("audio/wav", audio.GetProperty("contentType").GetString());
        Assert.Equal(3, audio.GetProperty("durationSeconds").GetInt32());
        var url = audio.GetProperty("url").GetString()!;
        Assert.EndsWith("/audio.wav", url);

        var anonymous = fixture.NewClient();
        var file = await anonymous.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("audio/wav", file.Content.Headers.ContentType!.MediaType);
        Assert.Contains("nosniff", file.Headers.GetValues("X-Content-Type-Options"));
        var bytes = await file.Content.ReadAsByteArrayAsync();
        Assert.Equal("RIFF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.DoesNotContain(TestAudio.Secret, Encoding.ASCII.GetString(bytes)); // Metadaten sind weg
        Assert.Equal(audio.GetProperty("sizeBytes").GetInt64(), bytes.Length);
    }

    [DatabaseFact]
    public async Task Audio_supports_range_requests_for_seeking()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var id = await CreateAudioWork(client);
        var url = (await Json(await UploadAudio(client, id, TestAudio.Wav(seconds: 3)))).GetProperty("url").GetString()!;

        var request = new HttpRequestMessage(HttpMethod.Get, url) { Headers = { Range = new RangeHeaderValue(100, 199) } };
        var partial = await fixture.NewClient().SendRawAsync(request);

        Assert.Equal(HttpStatusCode.PartialContent, partial.StatusCode);
        Assert.Equal(100, (await partial.Content.ReadAsByteArrayAsync()).Length);
        Assert.Equal(100, partial.Content.Headers.ContentRange!.From);
        Assert.Contains("bytes", partial.Headers.AcceptRanges);
    }

    [DatabaseFact]
    public async Task An_mp3_upload_loses_its_tags_and_gets_a_duration()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var id = await CreateAudioWork(client);

        var response = await UploadAudio(client, id, TestAudio.Mp3WithTags(frames: 115), "track.mp3", "audio/mpeg");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var audio = await Json(response);
        Assert.Equal("audio/mpeg", audio.GetProperty("contentType").GetString());
        Assert.Equal(3, audio.GetProperty("durationSeconds").GetInt32());
        var bytes = await fixture.NewClient().GetByteArrayAsync(audio.GetProperty("url").GetString()!);
        Assert.Equal(115 * TestAudio.FrameLength, bytes.Length);
        Assert.DoesNotContain(TestAudio.Secret, Encoding.ASCII.GetString(bytes));
    }

    [DatabaseFact]
    public async Task Files_that_are_not_audio_are_rejected_whatever_their_name_says()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var id = await CreateAudioWork(client);

        var response = await UploadAudio(client, id, TestImages.Png(200, 200), "evil.mp3", "audio/mpeg");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("audio_unsupported", await Code(response));
    }

    [DatabaseFact]
    public async Task Audio_cannot_be_added_to_an_image_work_or_to_the_work_of_someone_else()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var (other, _) = await fixture.CreateLoggedInUserAsync();
        var imageWork = (await Json(await client.PostAsync("/api/me/works", new { title = "Picture", discipline = "photography", visibility = "draft" })))
            .GetProperty("work").GetProperty("id").GetGuid();
        var audioWork = await CreateAudioWork(client);

        var wrongKind = await UploadAudio(client, imageWork, TestAudio.Wav(2));
        var foreign = await UploadAudio(other, audioWork, TestAudio.Wav(2));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrongKind.StatusCode);
        Assert.Equal("wrong_media_kind", await Code(wrongKind));
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAudio(fixture.NewClient(), audioWork, TestAudio.Wav(2))).StatusCode);
    }

    [DatabaseFact]
    public async Task Replacing_the_audio_deletes_the_old_file()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var id = await CreateAudioWork(client);
        var first = (await Json(await UploadAudio(client, id, TestAudio.Wav(2)))).GetProperty("url").GetString()!;
        var firstDirectory = DirectoryOf(first);
        Assert.True(Directory.Exists(firstDirectory));

        var second = await UploadAudio(client, id, TestAudio.Wav(3));

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(Directory.Exists(firstDirectory));
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.NewClient().GetAsync(first)).StatusCode);
    }

    // ---------- Veroeffentlichen ----------

    [DatabaseFact]
    public async Task An_audio_work_cannot_be_public_before_the_file_exists()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();

        var atCreation = await client.PostAsync("/api/me/works", AudioBody(visibility: "public"));
        var id = await CreateAudioWork(client);
        var atUpdate = await client.PutAsync($"/api/me/works/{id}", AudioBody(visibility: "public"));

        Assert.Equal(HttpStatusCode.BadRequest, atCreation.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, atUpdate.StatusCode);
        Assert.True((await Json(atUpdate)).GetProperty("errors").TryGetProperty("audio", out _));
    }

    [DatabaseFact]
    public async Task A_public_audio_work_shows_player_data_on_every_public_endpoint()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var id = await CreateAudioWork(client, AudioBody(title: "Public Track", transcript: "0:00 Waves."));
        await UploadAudio(client, id, TestAudio.Wav(2));
        var publish = await client.PutAsync($"/api/me/works/{id}", AudioBody(title: "Public Track", visibility: "public", transcript: "0:00 Waves."));
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        var visitor = fixture.NewClient();

        var detail = await Json(await visitor.GetAsync($"/api/profiles/{user.Username}/works/public-track"));
        var list = await Json(await visitor.GetAsync($"/api/profiles/{user.Username}/works"));
        var discover = await Json(await visitor.GetAsync("/api/works?q=public%20track"));

        Assert.Equal("Audio", detail.GetProperty("mediaKind").GetString());
        Assert.Equal(2, detail.GetProperty("audio").GetProperty("durationSeconds").GetInt32());
        Assert.Equal("0:00 Waves.", detail.GetProperty("transcript").GetString());
        Assert.Equal("Ambient", detail.GetProperty("genre").GetString());
        Assert.Equal(2, list[0].GetProperty("audio").GetProperty("durationSeconds").GetInt32());
        var item = discover.GetProperty("items")[0];
        Assert.Equal("Audio", item.GetProperty("mediaKind").GetString());
        Assert.EndsWith("/audio.wav", item.GetProperty("audio").GetProperty("url").GetString());
    }

    [DatabaseFact]
    public async Task Removing_the_audio_turns_a_public_work_back_into_a_draft_and_deletes_the_file()
    {
        var (client, user) = await fixture.CreateLoggedInUserAsync();
        var id = await CreateAudioWork(client, AudioBody(title: "Going Away"));
        var url = (await Json(await UploadAudio(client, id, TestAudio.Wav(2)))).GetProperty("url").GetString()!;
        await client.PutAsync($"/api/me/works/{id}", AudioBody(title: "Going Away", visibility: "public"));
        var directory = DirectoryOf(url);

        var delete = await client.DeleteAsync($"/api/me/works/{id}/audio");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.False(Directory.Exists(directory));
        var own = await Json(await client.GetAsync($"/api/me/works/{id}"));
        Assert.Equal("Draft", own.GetProperty("visibility").GetString());
        Assert.Equal(JsonValueKind.Null, own.GetProperty("work").GetProperty("audio").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.NewClient().GetAsync($"/api/profiles/{user.Username}/works/going-away")).StatusCode);
    }

    [DatabaseFact]
    public async Task A_share_link_shows_the_audio_of_a_private_work()
    {
        var (client, _) = await fixture.CreateLoggedInUserAsync();
        var id = await CreateAudioWork(client, AudioBody(title: "Shared Track", visibility: "private"));
        await UploadAudio(client, id, TestAudio.Wav(2));
        var token = (await Json(await client.PostAsync($"/api/me/works/{id}/share-link"))).GetProperty("token").GetString();

        var shared = await Json(await fixture.NewClient().GetAsync($"/api/shared/{token}"));

        Assert.Equal(2, shared.GetProperty("audio").GetProperty("durationSeconds").GetInt32());
    }
}
