import { useCallback, useEffect, useState, type DragEvent } from 'react'

type Doc = {
  id: string; name: string; status: 'waiting' | 'reading' | 'done' | 'refused'
  words: number; minutes: number; topWords: string[]; problem: string | null
}

async function upload(file: File) {
  const json = { 'Content-Type': 'application/json' }
  const start = await fetch('/api/documents', {
    method: 'POST', headers: json, body: JSON.stringify({ name: file.name, size: file.size }),
  })
  if (!start.ok) throw new Error((await start.json()).detail)
  const { id, uploadUrl } = await start.json()

  const stored = await fetch(uploadUrl, { method: 'PUT', headers: { 'Content-Type': 'text/plain' }, body: file })
  if (!stored.ok) throw new Error('The file could not be stored.')

  await fetch(`/api/documents/${id}/uploaded`, { method: 'POST' })
}

export default function App() {
  const [docs, setDocs] = useState<Doc[]>([])
  const [error, setError] = useState('')
  const [over, setOver] = useState(false)

  const load = useCallback(async () => {
    const response = await fetch('/api/documents')
    if (response.ok) setDocs(await response.json())
  }, [])

  useEffect(() => {
    const timer = setInterval(load, 1000)
    return () => clearInterval(timer)
  }, [load])

  async function take(files: FileList | null) {
    setError('')
    try {
      await Promise.all([...(files ?? [])].map(upload))
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Upload failed')
    }
    load()
  }

  function drop(event: DragEvent) {
    event.preventDefault()
    setOver(false)
    take(event.dataTransfer.files)
  }

  return (
    <main>
      <h1>Document reader</h1>
      <label className={over ? 'drop over' : 'drop'} onDrop={drop}
        onDragOver={e => { e.preventDefault(); setOver(true) }} onDragLeave={() => setOver(false)}>
        Drop text files here, or click to choose
        <input type="file" accept=".txt" multiple onChange={e => take(e.target.files)} />
      </label>
      {error && <p role="alert">{error}</p>}
      <ul>
        {docs.map(d => (
          <li key={d.id}>
            <b>{d.name}</b><em className={d.status}>{d.status}</em>
            {d.status === 'done' && <p>{d.words} words, about {d.minutes} min to read. Top words: {d.topWords.join(', ')}</p>}
            {d.problem && <p>{d.problem}</p>}
          </li>
        ))}
      </ul>
    </main>
  )
}
