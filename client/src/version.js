const fallbackVersion = 'Development'

export function resolveAppVersion(value) {
  return typeof value === 'string' && value.trim() ? value.trim() : fallbackVersion
}

export const appVersion = resolveAppVersion(import.meta.env.VITE_APP_VERSION)
