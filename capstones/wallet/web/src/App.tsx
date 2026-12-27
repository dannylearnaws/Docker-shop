import { QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query'
import { api } from './api'
import { Wallet } from './Wallet'

const client = new QueryClient()

function Wallets() {
  const accounts = useQuery({ queryKey: ['accounts'], queryFn: api.accounts })
  if (accounts.isPending) return <p>Loading...</p>
  if (accounts.isError) return <p role="alert">The wallet is closed. {accounts.error.message}</p>
  const [first, second] = accounts.data
  return <main><Wallet account={first} other={second} /><Wallet account={second} other={first} /></main>
}

export default function App() {
  return <QueryClientProvider client={client}><Wallets /></QueryClientProvider>
}
