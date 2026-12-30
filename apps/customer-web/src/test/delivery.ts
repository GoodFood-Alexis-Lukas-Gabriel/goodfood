import type { MissionStatus, Position, Route, Tracking } from '../api/deliveries'

/** Les réponses de Delivery, par la gateway, pour la commande o1. */
export const TRACKING = '/delivery/deliveries/by-order/o1'
export const STREAM = `${TRACKING}/stream`
export const ROUTE = '/delivery/deliveries/d1/route'

export function tracking(status: MissionStatus, lastPosition: Position | null = null): Tracking {
  return { deliveryId: 'd1', orderId: 'o1', status, lastPosition }
}

const start = { longitude: 3.0695, latitude: 50.6366 }
const destination = { longitude: 3.0533, latitude: 50.6314 }
export const route: Route = { start, destination, path: [start, destination], attribution: '© OpenStreetMap' }

/** Un flux de suivi que le test alimente, ferme ou coupe quand il veut. */
export function trackingStream() {
  const encoder = new TextEncoder()
  let connection: ReadableStreamDefaultController<Uint8Array<ArrayBuffer>>
  const body = new ReadableStream<Uint8Array<ArrayBuffer>>({
    start: (controller) => {
      connection = controller
    },
  })
  const write = (text: string) => connection.enqueue(encoder.encode(text))
  return {
    response: () => new Response(body),
    send: (latest: Tracking) => write(`event: tracking\ndata: ${JSON.stringify(latest)}\n\n`),
    /** Ce que Delivery écrit toutes les 15 s quand rien ne change. */
    keepAlive: () => write(': keep-alive\n\n'),
    close: () => connection.close(),
    cut: () => connection.error(new TypeError('network error')),
  }
}

/** Delivery pour un test qui parle d'autre chose : un état qui ne change pas, et un flux qui reste ouvert. */
export function deliveryRoutes(current: Tracking) {
  return {
    [TRACKING]: Response.json(current),
    [ROUTE]: Response.json(route),
    [STREAM]: () => trackingStream().response(),
  }
}
