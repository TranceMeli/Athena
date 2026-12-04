import { describe, expect, it } from 'vitest'
import {
  PLACEHOLDER_TITLE,
  TEMPLATES,
  buildWorkPayload,
  canPublish,
  checkFile,
  checklist,
  hasRealTitle,
  isWizardStep,
  neighbour,
  templateFor,
  type WizardForm
} from '../app/utils/wizard'

const form: WizardForm = {
  title: 'Blue Hour', description: 'Night.', discipline: 'photography', year: '2024', medium: '35 mm film', dimensions: '3:2',
  license: 'cc-by-nc', tags: 'night, city', genre: '', credits: '', transcript: ''
}

describe('templates', () => {
  it('has one audio template and image templates with a preselected discipline', () => {
    expect(TEMPLATES.filter(t => t.kind === 'Audio').map(t => t.id)).toEqual(['music'])
    expect(TEMPLATES.find(t => t.id === 'photography')?.discipline).toBe('photography')
    expect(TEMPLATES.find(t => t.id === 'other')?.fields).toContain('discipline')
  })

  it('finds the template of an existing work', () => {
    expect(templateFor('Audio', 'music-audio').id).toBe('music')
    expect(templateFor('Image', 'traditional-art').id).toBe('painting')
    expect(templateFor('Image', 'architecture').id).toBe('other')
  })
})

describe('title and steps', () => {
  it('treats the placeholder and blanks as no title', () => {
    expect(hasRealTitle(PLACEHOLDER_TITLE)).toBe(false)
    expect(hasRealTitle('   ')).toBe(false)
    expect(hasRealTitle(' Salt Fields ')).toBe(true)
  })

  it('knows the steps and their neighbours', () => {
    expect(isWizardStep('details')).toBe(true)
    expect(isWizardStep('nope')).toBe(false)
    expect(neighbour('medium', -1)).toBeNull()
    expect(neighbour('medium', 1)).toBe('files')
    expect(neighbour('visibility', 1)).toBeNull()
  })
})

describe('file check', () => {
  it('accepts jpeg, png and webp images by type or extension', () => {
    expect(checkFile('image', { name: 'a.PNG', type: 'image/png', size: 10 })).toBeNull()
    expect(checkFile('image', { name: 'a.jpg', type: '', size: 10 })).toBeNull()
    expect(checkFile('image', { name: 'a.gif', type: 'image/gif', size: 10 })).toBe('unsupportedType')
    expect(checkFile('image', { name: 'a.png', type: 'image/png', size: 16 * 1024 * 1024 })).toBe('tooLarge')
    expect(checkFile('image', { name: 'a.png', type: 'image/png', size: 0 })).toBe('empty')
  })

  it('accepts mp3 and wav audio only', () => {
    expect(checkFile('audio', { name: 'a.mp3', type: 'audio/mpeg', size: 10 })).toBeNull()
    expect(checkFile('audio', { name: 'a.wav', type: '', size: 10 })).toBeNull()
    expect(checkFile('audio', { name: 'a.flac', type: 'audio/flac', size: 10 })).toBe('unsupportedType')
    expect(checkFile('audio', { name: 'a.mp3', type: 'audio/mpeg', size: 101 * 1024 * 1024 })).toBe('tooLarge')
  })
})

describe('payload', () => {
  it('maps "link only" to a private work and clears the date for non-drafts', () => {
    const link = buildWorkPayload(form, 'Image', 'LinkOnly', '2030-01-01T10:00')
    expect(link.visibility).toBe('Private')
    expect(link.publishAt).toBeNull()
    expect(buildWorkPayload(form, 'Image', 'Public', '').visibility).toBe('Public')
  })

  it('keeps a publication date for drafts and cleans tags and numbers', () => {
    const draft = buildWorkPayload({ ...form, year: 2023, tags: ' a, b ,a' }, 'Audio', 'Draft', '2030-05-06T14:30')
    expect(draft.publishAt).toMatch(/^2030-05-06T/)
    expect(draft.year).toBe(2023)
    expect(draft.tags).toEqual(['a', 'b'])
    expect(draft.mediaKind).toBe('Audio')
    expect(buildWorkPayload({ ...form, year: '' }, 'Image', 'Draft', '').year).toBeNull()
  })
})

describe('checklist', () => {
  const image = { altText: 'A street' }

  it('is complete for an image work with title, cover and description', () => {
    const items = checklist({ title: 'Blue Hour', kind: 'Image', images: [image], audio: null, transcript: '' })
    expect(items.every(i => i.status === 'ok')).toBe(true)
    expect(canPublish(items)).toBe(true)
  })

  it('blocks without a real title or without images, but only warns about descriptions', () => {
    const noTitle = checklist({ title: PLACEHOLDER_TITLE, kind: 'Image', images: [image], audio: null, transcript: '' })
    expect(canPublish(noTitle)).toBe(false)
    const noImage = checklist({ title: 'X', kind: 'Image', images: [], audio: null, transcript: '' })
    expect(noImage.find(i => i.id === 'cover')?.status).toBe('missing')
    const noAlt = checklist({ title: 'X', kind: 'Image', images: [{ altText: null }, { altText: ' ' }, image], audio: null, transcript: '' })
    expect(noAlt.find(i => i.id === 'altText')).toEqual({ id: 'altText', status: 'warn', count: 2 })
    expect(canPublish(noAlt)).toBe(true)
  })

  it('needs the audio file for an audio work and recommends a transcript', () => {
    const audio = { id: 'a', url: '/a.wav', contentType: 'audio/wav', durationSeconds: 3, sizeBytes: 1 }
    const without = checklist({ title: 'T', kind: 'Audio', images: [], audio: null, transcript: '' })
    expect(without.find(i => i.id === 'audio')?.status).toBe('missing')
    expect(canPublish(without)).toBe(false)
    const withFile = checklist({ title: 'T', kind: 'Audio', images: [], audio, transcript: '' })
    expect(withFile.find(i => i.id === 'transcript')?.status).toBe('warn')
    expect(withFile.find(i => i.id === 'cover')?.status).toBe('warn')
    expect(canPublish(withFile)).toBe(true)
  })
})
