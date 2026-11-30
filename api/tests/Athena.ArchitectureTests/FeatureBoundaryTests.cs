using NetArchTest.Rules;

namespace Athena.ArchitectureTests;

/// <summary>
/// Modularer Monolith: Feature-Module (Athena.Api.Features.*) duerfen sich nicht direkt
/// aufeinander beziehen. Gemeinsamer Code liegt in Athena.Api.Common bzw. Infrastructure.
/// </summary>
public class FeatureBoundaryTests
{
    private const string FeaturesNamespace = "Athena.Api.Features";
    private static readonly System.Reflection.Assembly Api = typeof(Program).Assembly;

    private static IEnumerable<string> FeatureNames() =>
        Api.GetTypes()
            .Select(t => t.Namespace)
            .Where(ns => ns is not null && ns.StartsWith(FeaturesNamespace + ".", StringComparison.Ordinal))
            .Select(ns => ns!.Split('.')[3])
            .Distinct();

    [Fact]
    public void Features_do_not_depend_on_each_other()
    {
        var features = FeatureNames().ToList();

        foreach (var feature in features)
        {
            var others = features.Where(f => f != feature).Select(f => $"{FeaturesNamespace}.{f}").ToArray();
            if (others.Length == 0)
            {
                continue;
            }

            var result = Types.InAssembly(Api)
                .That().ResideInNamespace($"{FeaturesNamespace}.{feature}")
                .ShouldNot().HaveDependencyOnAny(others)
                .GetResult();

            Assert.True(result.IsSuccessful,
                $"Feature '{feature}' hat unerlaubte Abhaengigkeiten: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Common_code_does_not_depend_on_features()
    {
        var result = Types.InAssembly(Api)
            .That().ResideInNamespace("Athena.Api.Common")
            .ShouldNot().HaveDependencyOn(FeaturesNamespace)
            .GetResult();

        Assert.True(result.IsSuccessful);
    }
}
