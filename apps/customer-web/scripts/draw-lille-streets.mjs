// Dessine le fond de carte du suivi, src/delivery/lille-streets.svg : les rues, les parcs et l'eau autour du trajet de
// démonstration, d'après OpenStreetMap. À relancer si le cadre de src/delivery/lilleMap.ts change :
//
//   node scripts/draw-lille-streets.mjs
//
// Le site n'appelle jamais OpenStreetMap : il n'affiche que ce fichier. Données et licence : docs/recherches/demo-route.md
import { writeFile } from 'node:fs/promises'
import { LILLE_MAP, toMapPoint } from '../src/delivery/lilleMap.ts'

const OVERPASS_URL = 'https://overpass-api.de/api/interpreter'
const DRAWN_FILE = new URL('../src/delivery/lille-streets.svg', import.meta.url)

const MAIN_STREETS = ['trunk', 'primary', 'secondary', 'tertiary']
const SMALL_STREETS = ['residential', 'unclassified', 'living_street', 'pedestrian']
/** En mètres : un détail plus court ne se voit pas, et alourdit le fichier. */
const SMALLEST_SEGMENT = 4

const { west, east, north, south, width, height } = LILLE_MAP

async function readWays() {
  const frame = `(${south},${west},${north},${east})`
  const query = `[out:json][timeout:40];(
    way["highway"~"^(${[...MAIN_STREETS, ...SMALL_STREETS].join('|')})$"]${frame};
    way["leisure"="park"]${frame};
    way["natural"="water"]${frame};
  );out geom;`
  const answer = await fetch(OVERPASS_URL, {
    method: 'POST',
    // Sans ce nom, celui que Node envoie de lui-même est refusé (406).
    headers: { 'User-Agent': 'draw-streets-script' },
    body: new URLSearchParams({ data: query }),
  })
  if (!answer.ok) throw new Error(`OpenStreetMap a répondu ${answer.status}. Réessayer dans quelques minutes.`)
  return (await answer.json()).elements
}

function drawWay({ geometry }) {
  const points = geometry.map(({ lon, lat }) => toMapPoint({ longitude: lon, latitude: lat }))
  const kept = [points[0]]
  for (const point of points.slice(1)) {
    const last = kept.at(-1)
    const isDetail = Math.hypot(point.x - last.x, point.y - last.y) <= SMALLEST_SEGMENT
    if (!isDetail || point === points.at(-1)) kept.push(point)
  }
  return `M${kept.map(({ x, y }) => `${x} ${y}`).join('L')}`
}

const ways = await readWays()
const draw = (isWanted) => ways.filter(({ tags }) => isWanted(tags)).map(drawWay).join('')

await writeFile(
  DRAWN_FILE,
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${width} ${height}">
<!-- © les contributeurs d'OpenStreetMap, licence ODbL. Dessiné par scripts/draw-lille-streets.mjs. -->
<rect width="${width}" height="${height}" fill="#e9e4f4"/>
<path fill="#dfeedd" d="${draw((tags) => tags.leisure === 'park')}"/>
<path fill="#d6e6f5" d="${draw((tags) => tags.natural === 'water')}"/>
<g fill="none" stroke="#fff" stroke-linecap="round" stroke-linejoin="round">
<path stroke-width="12" d="${draw((tags) => SMALL_STREETS.includes(tags.highway))}"/>
<path stroke-width="22" d="${draw((tags) => MAIN_STREETS.includes(tags.highway))}"/>
</g>
</svg>
`,
)
console.log(`${ways.length} rues, parcs et plans d'eau dessinés dans ${DRAWN_FILE.pathname}`)
