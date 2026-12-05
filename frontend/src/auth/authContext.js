import { createContext, useContext } from 'react'

export const AuthContext = createContext(null)

// The signed-in account: { account, isStaff, loading, login, logout }.
export function useAuth() {
  return useContext(AuthContext)
}
