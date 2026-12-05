import { useEffect, useState } from 'react'
import { api, onUnauthorized } from '../api'
import { AuthContext } from './authContext'

export function AuthProvider({ children }) {
  const [account, setAccount] = useState(null)
  const [loading, setLoading] = useState(true)

  // The session lives in an HttpOnly cookie, so ask the API who is signed in.
  useEffect(() => {
    onUnauthorized(() => setAccount(null))
    api.get('/auth/me')
      .then(setAccount)
      .catch(() => setAccount(null))
      .finally(() => setLoading(false))
  }, [])

  async function login(email, password) {
    setAccount(await api.post('/auth/login', { email, password }))
  }

  async function logout() {
    await api.post('/auth/logout')
    setAccount(null)
  }

  const isStaff = account?.role === 'staff' || account?.role === 'dev'

  return (
    <AuthContext.Provider value={{ account, isStaff, loading, login, logout }}>
      {children}
    </AuthContext.Provider>
  )
}
