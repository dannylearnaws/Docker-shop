import { useQuery } from '@tanstack/react-query'
import { api, time } from './api'

export function Visits({ role }: { role: string }) {
  const visits = useQuery({ queryKey: ['visits'], queryFn: api.visits, refetchInterval: 3000 })

  return (
    <section>
      <h2>{role === 'doctor' ? 'All visits' : 'My visits'}</h2>
      {visits.data?.length === 0 && <p>Nothing booked yet.</p>}
      <ul>
        {visits.data?.map(v => (
          <li key={v.id}>
            <span><b>{time(v.start)}</b><br />{role === 'doctor' ? v.patient : v.doctor}</span>
            {v.reminderSent && <em>Reminder sent</em>}
          </li>
        ))}
      </ul>
    </section>
  )
}
