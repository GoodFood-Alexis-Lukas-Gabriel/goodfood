import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { SILENCE_LIMIT_MS, readEventData } from './eventStream'

const encode = (text: string) => new TextEncoder().encode(text)

/** Un flux qui envoie ces morceaux, puis se ferme, sauf si on lui demande de rester ouvert. */
function streamOf(chunks: Uint8Array<ArrayBuffer>[], { staysOpen = false, onCancel = () => {} } = {}) {
  return new ReadableStream<Uint8Array<ArrayBuffer>>({
    start(controller) {
      for (const chunk of chunks) controller.enqueue(chunk)
      if (!staysOpen) controller.close()
    },
    cancel: onCancel,
  })
}

async function readAll(chunks: Uint8Array<ArrayBuffer>[]): Promise<string[]> {
  const read: string[] = []
  for await (const data of readEventData(streamOf(chunks))) read.push(data)
  return read
}

describe('readEventData', () => {
  it('rend chaque événement, même quand plusieurs arrivent ensemble', async () => {
    expect(await readAll([encode('event: tracking\ndata: un\n\nevent: tracking\ndata: deux\n\n')])).toEqual(['un', 'deux'])
  })

  it('recolle un événement coupé à n’importe quel endroit, même au milieu d’une lettre accentuée', async () => {
    const bytes = encode('event: tracking\ndata: Théâtre\n\ndata: fin\n\n')
    for (let cut = 1; cut < bytes.length; cut += 1) {
      expect(await readAll([bytes.slice(0, cut), bytes.slice(cut)])).toEqual(['Théâtre', 'fin'])
    }
  })

  it('saute les commentaires, qui ne servent qu’à garder la connexion ouverte', async () => {
    expect(await readAll([encode(': keep-alive\n\ndata: un\n\n')])).toEqual(['un'])
  })

  it('ne rend pas un événement que la fin du flux a coupé', async () => {
    expect(await readAll([encode('data: un\n\ndata: {"incomplet"')])).toEqual(['un'])
  })

  it('ferme la connexion quand l’appelant arrête de lire', async () => {
    const onCancel = vi.fn()
    for await (const data of readEventData(streamOf([encode('data: un\n\n')], { staysOpen: true, onCancel }))) {
      expect(data).toBe('un')
      break
    }
    await vi.waitFor(() => expect(onCancel).toHaveBeenCalled())
  })

  describe('quand la connexion se tait', () => {
    beforeEach(() => vi.useFakeTimers())
    afterEach(() => vi.useRealTimers())

    it('la ferme et le signale, au lieu d’attendre sans fin', async () => {
      const onCancel = vi.fn()
      const events = readEventData(streamOf([encode('data: un\n\n')], { staysOpen: true, onCancel }))
      await events.next()

      const silence = expect(events.next()).rejects.toThrow('Le flux ne dit plus rien.')
      await vi.advanceTimersByTimeAsync(SILENCE_LIMIT_MS)

      await silence
      expect(onCancel).toHaveBeenCalled()
    })
  })
})
