/** Contratos de /api/session y /api/account (AuthContracts.cs y SessionController.cs). */
export interface UserProfile {
  id: string | number
  email: string
  firstName: string | null
  lastName: string | null
  phoneNumber: string | null
  twoFactorEnabled: boolean
  roles: string[]
  permissions: string[]
}

export interface BrowserSession {
  user: UserProfile | null
  sessionId: string | null
  /** Administrador sin 2FA: no puede usar sus permisos hasta activarla. */
  twoFactorRequired: boolean
  antiforgeryToken: string
}

export interface BrowserLogin {
  requiresTwoFactor: boolean
  twoFactorToken: string | null
}

export interface DeviceSession {
  id: string
  lastActivityAt: string
  expiresAt: string
  ipAddress: string | null
  userAgent: string | null
}

export interface TwoFactorStatus {
  isEnabled: boolean
  recoveryCodesLeft: number
}

export interface TwoFactorSetup {
  sharedKey: string
  authenticatorUri: string
}

export interface RecoveryCodes {
  recoveryCodes: string[]
}
