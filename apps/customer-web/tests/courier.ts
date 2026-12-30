import { expect } from '@playwright/test'

/**
 * Le livreur de démonstration, joué par l'API de Delivery : son appli mobile n'existe pas encore. Les mêmes appels sont
 * dans tests/end-to-end/run.sh (dette DL-62 du livret).
 */

const DELIVERY_ANSWER_TIMEOUT_MS = 12_000 // la gateway abandonne après 10 s, et le dit elle-même

// Le fetch de Node, et pas le client HTTP de Playwright : quand un appel échoue, celui-ci écrit le jeton dans le journal.
function callDelivery(method: 'GET' | 'POST', path: string, token = ''): Promise<Response> {
  return fetch(`${process.env.PUBLIC_URL}/delivery/deliveries/${path}`, {
    method,
    headers: { Authorization: `Bearer ${token}` },
    signal: AbortSignal.timeout(DELIVERY_ANSWER_TIMEOUT_MS),
  })
}

/** Attend que Delivery ait reçu la demande de la Saga. C'est la cliente qui trouve la mission, par sa commande. */
export async function waitForMission(orderId: string): Promise<string> {
  let missionId = ''
  const readMission = async () => {
    const answer = await callDelivery('GET', `by-order/${orderId}`, process.env.CLIENT_TOKEN)
    if (answer.ok) {
      missionId = (await answer.json()).deliveryId
    }
    return answer.status
  }
  await expect.poll(readMission, { message: 'Delivery propose la mission' }).toBe(200)
  return missionId
}

export async function advanceMission(missionId: string, action: 'accept' | 'pickup' | 'complete'): Promise<void> {
  const answer = await callDelivery('POST', `${missionId}/${action}`, process.env.COURIER_TOKEN)
  expect(answer.status, `le livreur : ${action}`).toBe(200)
}
