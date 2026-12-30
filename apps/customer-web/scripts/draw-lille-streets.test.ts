import { afterEach, expect, it, vi } from 'vitest'
import { LILLE_MAP } from '../src/delivery/lilleMap.ts'

const { writeFile } = vi.hoisted(() => ({ writeFile: vi.fn() }))
vi.mock('node:fs/promises', () => ({ writeFile, default: { writeFile } }))

const { west, east, north, south, width, height } = LILLE_MAP
const northWest = { lon: west, lat: north }
const justBeside = { lon: west + 0.00001, lat: north }
const southEast = { lon: east, lat: south }

/** Lance le script, comme `node scripts/draw-lille-streets.mjs`, avec cette réponse d'OpenStreetMap. */
async function runScript(answer: Response) {
  vi.stubGlobal('fetch', async () => answer)
  vi.spyOn(console, 'log').mockReturnValue()
  vi.resetModules()
  await import('./draw-lille-streets.mjs')
}

afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
  writeFile.mockReset()
})

it('dessine chaque rue, parc et plan d’eau à sa place, sans les détails trop petits', async () => {
  const elements = [
    { tags: { highway: 'residential' }, geometry: [northWest, justBeside, southEast] },
    { tags: { highway: 'primary' }, geometry: [southEast, northWest] },
    { tags: { leisure: 'park' }, geometry: [northWest, southEast, northWest] },
    { tags: { natural: 'water' }, geometry: [southEast, northWest, southEast] },
  ]

  await runScript(Response.json({ elements }))

  const [[file, drawing]] = writeFile.mock.calls
  const [topLeft, bottomRight] = ['0 0', `${width} ${height}`]
  expect(String(file)).toMatch(/src\/delivery\/lille-streets\.svg$/)
  expect(drawing).toContain(`<path stroke-width="12" d="M${topLeft}L${bottomRight}"/>`)
  expect(drawing).toContain(`<path stroke-width="22" d="M${bottomRight}L${topLeft}"/>`)
  expect(drawing).toContain(`<path fill="#dfeedd" d="M${topLeft}L${bottomRight}L${topLeft}"/>`)
  expect(drawing).toContain(`<path fill="#d6e6f5" d="M${bottomRight}L${topLeft}L${bottomRight}"/>`)
  expect(drawing).toContain('© les contributeurs d\'OpenStreetMap, licence ODbL')
})

it('garde l’ancien dessin quand OpenStreetMap ne répond pas', async () => {
  await expect(runScript(new Response(null, { status: 504 }))).rejects.toThrow('OpenStreetMap a répondu 504')

  expect(writeFile).not.toHaveBeenCalled()
})
