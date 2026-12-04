/**
 * Globaler Audio-Player. Es gibt genau ein Audio-Element fuer die ganze Anwendung, damit die Wiedergabe
 * beim Navigieren weiterlaeuft (Mini-Player). Nichts startet von selbst: abgespielt wird nur nach einer Nutzeraktion.
 */
let element: HTMLAudioElement | null = null

export function usePlayer() {
  const track = useState<PlayerTrack | null>('player-track', () => null)
  const playing = useState('player-playing', () => false)
  const time = useState('player-time', () => 0)
  const duration = useState('player-duration', () => 0)
  const volume = useState('player-volume', () => 1)
  const muted = useState('player-muted', () => false)
  const rate = useState('player-rate', () => 1)
  const failed = useState('player-failed', () => false)

  function audio(): HTMLAudioElement {
    if (!element) {
      element = new Audio()
      element.preload = 'none'
      element.addEventListener('timeupdate', () => {
        time.value = element?.currentTime ?? 0
      })
      element.addEventListener('durationchange', () => {
        const value = element?.duration ?? 0
        if (Number.isFinite(value) && value > 0) {
          duration.value = value
        }
      })
      element.addEventListener('play', () => {
        playing.value = true
      })
      element.addEventListener('pause', () => {
        playing.value = false
      })
      element.addEventListener('ended', () => {
        playing.value = false
        time.value = 0
        if (element) {
          element.currentTime = 0
        }
      })
      element.addEventListener('error', () => {
        failed.value = true
        playing.value = false
      })
    }
    return element
  }

  function isCurrent(id: string): boolean {
    return track.value?.id === id
  }

  function load(next: PlayerTrack) {
    if (isCurrent(next.id)) {
      return
    }
    const el = audio()
    el.pause()
    el.src = next.url
    el.volume = volume.value
    el.muted = muted.value
    el.playbackRate = rate.value
    track.value = next
    time.value = 0
    duration.value = next.durationSeconds
    failed.value = false
  }

  async function play(next?: PlayerTrack) {
    if (next) {
      load(next)
    }
    if (!track.value) {
      return
    }
    try {
      await audio().play()
      failed.value = false
    } catch {
      failed.value = true
    }
  }

  function pause() {
    audio().pause()
  }

  async function toggle(next?: PlayerTrack) {
    if (next && !isCurrent(next.id)) {
      await play(next)
    } else if (playing.value) {
      pause()
    } else {
      await play()
    }
  }

  function seek(seconds: number) {
    if (!track.value) {
      return
    }
    const target = clampTime(seconds, duration.value || track.value.durationSeconds)
    audio().currentTime = target
    time.value = target
  }

  function skip(delta: number) {
    seek(time.value + delta)
  }

  function setVolume(value: number) {
    volume.value = Math.min(1, Math.max(0, value))
    audio().volume = volume.value
    if (volume.value > 0 && muted.value) {
      setMuted(false)
    }
  }

  function setMuted(value: boolean) {
    muted.value = value
    audio().muted = value
  }

  function setRate(value: number) {
    rate.value = value
    audio().playbackRate = value
  }

  function stop() {
    if (element) {
      element.pause()
      element.removeAttribute('src')
      element.load()
    }
    track.value = null
    playing.value = false
    time.value = 0
    duration.value = 0
    failed.value = false
  }

  return { track, playing, time, duration, volume, muted, rate, failed, isCurrent, load, play, pause, toggle, seek, skip, setVolume, setMuted, setRate, stop }
}
