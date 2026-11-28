import { useEffect, useRef } from 'react'
import { useLocation } from 'react-router-dom'

const CHECK_INTERVAL_MS = 60_000

async function latestBuild(): Promise<string | null> {
  try {
    const response = await fetch('/version.json', { cache: 'no-store' })
    if (!response.ok) return null
    const data: unknown = await response.json()
    return typeof data === 'object' && data !== null && 'build' in data && typeof data.build === 'string' ? data.build : null
  } catch {
    return null
  }
}

export function isOutdated(current: string, latest: string | null) {
  return latest !== null && latest !== current
}

export function VersionWatcher() {
  const location = useLocation()
  const outdated = useRef(false)
  const firstPath = useRef(location.pathname)

  useEffect(() => {
    const check = () =>
      latestBuild().then((latest) => {
        if (isOutdated(__BUILD_ID__, latest)) outdated.current = true
      })
    check()
    const timer = window.setInterval(check, CHECK_INTERVAL_MS)
    const onVisible = () => document.visibilityState === 'visible' && check()
    document.addEventListener('visibilitychange', onVisible)
    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [])

  useEffect(() => {
    if (location.pathname === firstPath.current) return
    firstPath.current = location.pathname
    if (outdated.current) window.location.reload()
  }, [location.pathname])

  return null
}
