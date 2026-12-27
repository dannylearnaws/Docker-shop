export type Account = { id: number; owner: string; balance: number }
export type Entry = { id: number; amount: number; text: string; at: string }

async function get<T>(path: string): Promise<T> {
  const response = await fetch('/api' + path)
  if (!response.ok) throw new Error(`Error ${response.status}`)
  return response.json()
}

export const api = {
  accounts: () => get<Account[]>('/accounts'),
  entries: (id: number) => get<Entry[]>(`/accounts/${id}/entries`),
  send: async (key: string, fromId: number, toId: number, amount: number) => {
    const response = await fetch(`/api/transfers/${key}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ fromId, toId, amount }),
    })
    if (!response.ok) throw new Error((await response.json().catch(() => null))?.detail ?? `Error ${response.status}`)
  },
}
