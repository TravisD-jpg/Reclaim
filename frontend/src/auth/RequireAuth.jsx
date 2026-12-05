import { Center, Loader } from '@mantine/core'
import { Navigate, Outlet, useLocation } from 'react-router'
import { useAuth } from './authContext'

// Sends signed-out visitors to the login page, and non-staff away from staff-only pages.
export function RequireAuth({ staffOnly = false }) {
  const { account, isStaff, loading } = useAuth()
  const location = useLocation()

  if (loading) {
    return <Center h="100vh"><Loader /></Center>
  }
  if (!account) {
    return <Navigate to="/login" replace state={{ from: location }} />
  }
  if (staffOnly && !isStaff) {
    return <Navigate to="/" replace />
  }
  return <Outlet />
}
