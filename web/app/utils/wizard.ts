/** Logic of the upload wizard (pure, so that it can be tested). */
import { AUDIO_MAX_BYTES, WORK_IMAGE_MAX_BYTES, fromLocalInput, parseCredits, parseTags, type MediaKind, type WorkImage, type AudioInfo } from './works'

export type WizardStep = 'medium' | 'files' | 'details' | 'visibility'

export const WIZARD_STEPS: WizardStep[] = ['medium', 'files', 'details', 'visibility']

export function isWizardStep(value: unknown): value is WizardStep {
  return typeof value === 'string' && (WIZARD_STEPS as string[]).includes(value)
}

/** Name the wizard gives the draft before the title is entered. */
export const PLACEHOLDER_TITLE = 'Untitled work'

export function hasRealTitle(title: string): boolean {
  const trimmed = title.trim()
  return trimmed.length > 0 && trimmed !== PLACEHOLDER_TITLE
}

export type TemplateId = 'photography' | 'painting' | 'digital' | 'music' | 'other'
export type WorkField = 'medium' | 'dimensions' | 'genre' | 'credits' | 'transcript' | 'discipline'

export interface WorkTemplate {
  id: TemplateId
  kind: MediaKind
  /** Preselected discipline (null: the artist chooses in the step "Details"). */
  discipline: string | null
  /** Fields that appear in the step "Details" in addition to title, description, year and tags. */
  fields: WorkField[]
}

export const TEMPLATES: WorkTemplate[] = [
  { id: 'photography', kind: 'Image', discipline: 'photography', fields: ['medium', 'dimensions'] },
  { id: 'painting', kind: 'Image', discipline: 'traditional-art', fields: ['medium', 'dimensions'] },
  { id: 'digital', kind: 'Image', discipline: 'digital-art', fields: ['medium', 'dimensions'] },
  { id: 'music', kind: 'Audio', discipline: 'music-audio', fields: ['genre', 'credits', 'transcript'] },
  { id: 'other', kind: 'Image', discipline: null, fields: ['discipline', 'medium', 'dimensions'] }
]

export function templateById(id: string | null | undefined): WorkTemplate {
  return TEMPLATES.find(t => t.id === id) ?? TEMPLATES[0]!
}

/** Derive the template for an existing work (when resuming a draft) from kind and discipline. */
export function templateFor(kind: MediaKind, discipline: string): WorkTemplate {
  if (kind === 'Audio') {
    return templateById('music')
  }
  return TEMPLATES.find(t => t.kind === 'Image' && t.discipline === discipline) ?? templateById('other')
}

// ---------- Files ----------

export type FileProblem = 'unsupportedType' | 'tooLarge' | 'empty'

const IMAGE_TYPES = ['image/jpeg', 'image/png', 'image/webp']

function extension(name: string): string {
  const dot = name.lastIndexOf('.')
  return dot >= 0 ? name.slice(dot + 1).toLowerCase() : ''
}

/** Quick pre-check in the browser; the API checks authoritatively (content, format, size). */
export function checkFile(kind: 'image' | 'audio', file: { name: string, type: string, size: number }): FileProblem | null {
  if (file.size === 0) {
    return 'empty'
  }
  if (kind === 'image') {
    const ext = extension(file.name)
    const typeOk = IMAGE_TYPES.includes(file.type) || ['jpg', 'jpeg', 'png', 'webp'].includes(ext)
    if (!typeOk) {
      return 'unsupportedType'
    }
    return file.size > WORK_IMAGE_MAX_BYTES ? 'tooLarge' : null
  }
  const ext = extension(file.name)
  const typeOk = ['audio/mpeg', 'audio/wav', 'audio/x-wav', 'audio/wave'].includes(file.type) || ['mp3', 'wav'].includes(ext)
  if (!typeOk) {
    return 'unsupportedType'
  }
  return file.size > AUDIO_MAX_BYTES ? 'tooLarge' : null
}

// ---------- Form and request ----------

export interface WizardForm {
  title: string
  description: string
  discipline: string
  year: string | number
  medium: string
  dimensions: string
  license: string
  tags: string
  genre: string
  credits: string
  transcript: string
}

export type VisibilityChoice = 'Draft' | 'Public' | 'LinkOnly' | 'Private'

/** Body for POST and PUT /api/me/works. "Link only" is technically a private work plus a friend link. */
export function buildWorkPayload(
  form: WizardForm,
  kind: MediaKind,
  choice: VisibilityChoice,
  publishAt: string
): Record<string, unknown> {
  const year = String(form.year ?? '').trim()
  return {
    title: form.title,
    description: form.description,
    discipline: form.discipline,
    year: year ? Number(year) : null,
    medium: form.medium,
    dimensions: form.dimensions,
    license: form.license,
    tags: parseTags(form.tags),
    mediaKind: kind,
    genre: form.genre,
    credits: parseCredits(form.credits),
    transcript: form.transcript,
    visibility: choice === 'LinkOnly' ? 'Private' : choice,
    publishAt: choice === 'Draft' ? fromLocalInput(publishAt) : null
  }
}

// ---------- Checklist before publishing ----------

export type CheckId = 'title' | 'cover' | 'altText' | 'audio' | 'transcript'
export type CheckStatus = 'ok' | 'warn' | 'missing'

export interface CheckItem {
  id: CheckId
  status: CheckStatus
  /** Count (e.g. images without a description), for the text. */
  count?: number
}

/**
 * "missing" blocks publishing (no title, no file), "warn" is a hint
 * (missing image description or missing transcript).
 */
export function checklist(input: {
  title: string
  kind: MediaKind
  images: Pick<WorkImage, 'altText'>[]
  audio: AudioInfo | null
  transcript: string
}): CheckItem[] {
  const items: CheckItem[] = [{ id: 'title', status: hasRealTitle(input.title) ? 'ok' : 'missing' }]

  if (input.kind === 'Audio') {
    items.push({ id: 'audio', status: input.audio ? 'ok' : 'missing' })
    items.push({ id: 'transcript', status: input.transcript.trim() ? 'ok' : 'warn' })
  }

  items.push({ id: 'cover', status: input.images.length > 0 ? 'ok' : input.kind === 'Image' ? 'missing' : 'warn' })

  const withoutAlt = input.images.filter(i => !i.altText?.trim()).length
  items.push({ id: 'altText', status: withoutAlt === 0 ? 'ok' : 'warn', count: withoutAlt })
  return items
}

export function canPublish(items: CheckItem[]): boolean {
  return items.every(item => item.status !== 'missing')
}

/** Next or previous step (null at the edge). */
export function neighbour(step: WizardStep, delta: -1 | 1): WizardStep | null {
  return WIZARD_STEPS[WIZARD_STEPS.indexOf(step) + delta] ?? null
}
