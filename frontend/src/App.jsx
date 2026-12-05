import { Route, Routes } from 'react-router'
import { RequireAuth } from './auth/RequireAuth'
import { AppLayout } from './layout/AppLayout'
import { CatalogPage } from './pages/CatalogPage'
import { ClaimsPage } from './pages/ClaimsPage'
import { ItemDetailPage } from './pages/ItemDetailPage'
import { ItemFormPage } from './pages/ItemFormPage'
import { LoginPage } from './pages/LoginPage'
import { LostReportDetailPage } from './pages/LostReportDetailPage'
import { LostReportFormPage } from './pages/LostReportFormPage'
import { LostReportsPage } from './pages/LostReportsPage'
import { VerificationPage } from './pages/VerificationPage'

function App() {
  return (
    <Routes>
      <Route path="login" element={<LoginPage />} />
      <Route element={<RequireAuth />}>
        <Route element={<AppLayout />}>
          <Route index element={<CatalogPage />} />
          <Route path="items/:id" element={<ItemDetailPage />} />
          <Route path="lost-reports" element={<LostReportsPage />} />
          <Route path="lost-reports/new" element={<LostReportFormPage />} />
          <Route path="lost-reports/:id" element={<LostReportDetailPage />} />
          <Route element={<RequireAuth staffOnly />}>
            <Route path="items/new" element={<ItemFormPage />} />
            <Route path="items/:id/edit" element={<ItemFormPage />} />
            <Route path="claims" element={<ClaimsPage />} />
            <Route path="verification" element={<VerificationPage />} />
          </Route>
        </Route>
      </Route>
    </Routes>
  )
}

export default App
