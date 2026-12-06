import { QueryCache, QueryClient } from '@tanstack/react-query'
import { ApiError } from './client'
import { keys } from './keys'

export function createQueryClient() {
  const client: QueryClient = new QueryClient({
    queryCache: new QueryCache({
      // Signed out elsewhere, removed from the household, another role: the session says what is true now, and the gates follow it.
      onError: (error) => {
        if (error instanceof ApiError && (error.status === 401 || error.status === 403)) void client.invalidateQueries({ queryKey: keys.session })
      },
    }),
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        // A wrong request stays wrong. Only connection and server problems are worth a second try.
        retry: (failures, error) => failures < 1 && !(error instanceof ApiError && error.status < 500),
        // The app and its API are on the same PC, so being offline does not matter.
        networkMode: 'always',
      },
      mutations: { networkMode: 'always' },
    },
  })
  return client
}
