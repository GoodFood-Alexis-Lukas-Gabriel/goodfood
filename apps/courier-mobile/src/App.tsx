import { Navigate, Route, Routes } from 'react-router'
import { useAuth } from './auth/authContext'
import { MissionPage } from './missions/MissionPage'
import { useMissions } from './missions/missionsContext'
import { MissionsPage } from './missions/MissionsPage'
import { MissionsProvider } from './missions/MissionsProvider'
import { LoginPage } from './pages/LoginPage'
import { NotCourierPage } from './pages/NotCourierPage'

function CourierPages() {
  const { isNotCourier } = useMissions()
  if (isNotCourier) return <NotCourierPage />
  return (
    <Routes>
      <Route index element={<MissionsPage />} />
      <Route path="/courses/:missionId" element={<MissionPage />} />
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}

export function App() {
  const { courier } = useAuth()
  if (!courier) return <LoginPage />
  return (
    // key : un autre livreur repart de zéro, sans les courses ni les étapes en attente du précédent.
    <MissionsProvider key={courier.id} courierId={courier.id}>
      <CourierPages />
    </MissionsProvider>
  )
}
