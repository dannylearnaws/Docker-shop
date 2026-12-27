export type Doctor = { id: number; name: string; field: string }
export type Visit = { id: string; patient: string; doctor: string; start: string; reminderSent: boolean }

async function call<T>(path: string, body?: unknown): Promise<T> {
  const response = await fetch('/api' + path, body === undefined ? undefined : {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new Error(problem?.detail ?? `Error ${response.status}`)
  }
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

export const api = {
  login: (name: string, role: string) => call('/login', { name, role }),
  doctors: () => call<Doctor[]>('/doctors'),
  free: (doctor: number, day: string) => call<string[]>(`/doctors/${doctor}/free?day=${day}`),
  book: (doctorId: number, start: string) => call<void>('/appointments', { doctorId, start }),
  visits: () => call<Visit[]>('/appointments'),
}

export const time = (iso: string) =>
  new Date(iso).toLocaleString('en-GB', { weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit', timeZone: 'UTC' })
