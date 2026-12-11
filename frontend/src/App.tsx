import React, { Suspense } from 'react'
import { setApiBaseUrl } from '@uiforge/core/runtime'
import '@uiforge/core/style.css'
// Đăng ký toàn bộ các module Business Logic mẫu (dùng nhẹ @uiforge/core/runtime)
import './logic'

// Lazy-load UIForge Studio Shell từ @uiforge/core/studio (SDD-019 v2.0 Multi-Entrypoint)
const LazyUIForgeApp = React.lazy(() =>
  import('@uiforge/core/studio').then((m) => ({ default: m.UIForgeApp }))
)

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
  return (
    <Suspense
      fallback={
        <div className="min-h-screen flex items-center justify-center bg-slate-950 text-slate-300 text-xs font-mono">
          Đang khởi tạo UIForge Workspace...
        </div>
      }
    >
      <LazyUIForgeApp />
    </Suspense>
  )
}

export default App
