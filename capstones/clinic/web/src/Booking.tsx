import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api, time } from './api'

function nextWorkday() {
  const day = new Date()
  do day.setUTCDate(day.getUTCDate() + 1)
  while (day.getUTCDay() === 0 || day.getUTCDay() === 6)
  return day.toISOString().slice(0, 10)
}

export function Booking() {
  const client = useQueryClient()
  const [doctor, setDoctor] = useState(1)
  const [day, setDay] = useState(nextWorkday)
  const doctors = useQuery({ queryKey: ['doctors'], queryFn: api.doctors })
  const free = useQuery({ queryKey: ['free', doctor, day], queryFn: () => api.free(doctor, day) })
  const book = useMutation({
    mutationFn: (start: string) => api.book(doctor, start),
    onSettled: () => client.invalidateQueries(),
  })

  return (
    <section>
      <h2>Book a visit</h2>
      <div className="doctors">
        {doctors.data?.map(d => (
          <button key={d.id} className={d.id === doctor ? 'chosen' : 'quiet'} onClick={() => setDoctor(d.id)}>
            <b>{d.name}</b>{d.field}
          </button>
        ))}
      </div>
      <label>Day <input type="date" value={day} onChange={e => setDay(e.target.value)} /></label>
      <div className="times">
        {free.data?.map(start => (
          <button key={start} disabled={book.isPending} onClick={() => book.mutate(start)}>{time(start).slice(-5)}</button>
        ))}
        {free.data?.length === 0 && <p>No free times on this day.</p>}
      </div>
      {book.isError && <p role="alert">{book.error.message}</p>}
    </section>
  )
}
