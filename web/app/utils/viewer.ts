/** Zoom logic of the image viewer (pure, so that it can be tested). */

export const MIN_SCALE = 1
export const MAX_SCALE = 4
const STEP = 1.25

export function clampScale(scale: number): number {
  if (!Number.isFinite(scale)) {
    return MIN_SCALE
  }
  return Math.min(MAX_SCALE, Math.max(MIN_SCALE, scale))
}

export function zoomIn(scale: number): number {
  return clampScale(Math.round(scale * STEP * 100) / 100)
}

export function zoomOut(scale: number): number {
  return clampScale(Math.round((scale / STEP) * 100) / 100)
}

/** New scale for a two-finger zoom from the distance of the fingers at the start and now. */
export function pinchScale(startScale: number, startDistance: number, distance: number): number {
  if (startDistance <= 0) {
    return clampScale(startScale)
  }
  return clampScale(startScale * (distance / startDistance))
}

/** Double click: zooms to double; if already zoomed in, back to "fit". */
export function toggleScale(scale: number): number {
  return scale > MIN_SCALE ? MIN_SCALE : 2
}

export function percent(scale: number): number {
  return Math.round(scale * 100)
}
