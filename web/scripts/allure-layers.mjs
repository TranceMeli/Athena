// The level of a test for the pyramid: the adapters do not set it, so it comes from the framework
// (and, for the API tests, from the test project).
import { readdirSync, readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

function layerOf(label) {
  switch (label('framework')) {
    case 'vitest': return 'unit'
    case 'playwright': return 'e2e'
    case 'xUnit.net': {
      const project = `${label('parentSuite') ?? ''} ${label('testClass') ?? ''}`
      if (project.includes('IntegrationTests')) return 'integration'
      if (project.includes('ArchitectureTests')) return 'architecture'
      return 'unit'
    }
    default: return null
  }
}

export function addLayers(resultsDir) {
  for (const file of readdirSync(resultsDir).filter((f) => f.endsWith('-result.json'))) {
    const path = join(resultsDir, file)
    const result = JSON.parse(readFileSync(path, 'utf8'))
    const label = (name) => result.labels?.find((l) => l.name === name)?.value
    if (label('layer')) continue
    const layer = layerOf(label)
    if (!layer) continue
    result.labels = [...(result.labels ?? []), { name: 'layer', value: layer }]
    writeFileSync(path, JSON.stringify(result))
  }
}
