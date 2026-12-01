import { UIForgeApp, setApiBaseUrl } from '@uiforge/core'
import '@uiforge/core/style.css'
// Đăng ký toàn bộ các module Business Logic mẫu
import './logic'

// Thiết lập API URL đồng bộ ngay trước khi render:
// - Ưu tiên VITE_API_URL nếu có
// - Production mặc định dùng cùng origin (Nginx reverse proxy /api & /hubs -> zero CORS)
// - Development fallback localhost:5048
const resolvedApiUrl =
  import.meta.env.VITE_API_URL ||
  (import.meta.env.PROD && typeof window !== 'undefined'
    ? window.location.origin
    : 'http://localhost:5048')

setApiBaseUrl(resolvedApiUrl)

export function App() {
  return <UIForgeApp />
}

export default App
