import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState, type FormEvent } from 'react'
import { api, type Account } from './api'

export function Wallet({ account, other }: { account: Account; other: Account }) {
  const client = useQueryClient()
  const [amount, setAmount] = useState('')
  const key = useRef(crypto.randomUUID())
  const entries = useQuery({ queryKey: ['entries', account.id], queryFn: () => api.entries(account.id) })
  const send = useMutation({
    mutationFn: () => api.send(key.current, account.id, other.id, Number(amount)),
    retry: 2,
    onSuccess: () => {
      key.current = crypto.randomUUID()
      setAmount('')
    },
    onSettled: () => client.invalidateQueries(),
  })

  function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (Number(amount) > 0) send.mutate()
  }

  return (
    <section>
      <h2>{account.owner}<strong>{account.balance.toFixed(2)}</strong></h2>
      <form onSubmit={handleSubmit}>
        <label>Send to {other.owner}
          <input inputMode="decimal" value={amount} onChange={e => setAmount(e.target.value)} />
        </label>
        <button disabled={send.isPending}>Send</button>
      </form>
      <p role="alert">{send.error?.message}</p>
      <ul>
        {entries.data?.map(e => (
          <li key={e.id}>{e.text}<b className={e.amount < 0 ? 'out' : 'in'}>{e.amount > 0 && '+'}{e.amount.toFixed(2)}</b></li>
        ))}
      </ul>
    </section>
  )
}
