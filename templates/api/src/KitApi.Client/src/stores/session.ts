import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import type { BrowserLogin, BrowserSession } from '@/api/account'
import type { ApiResult } from '@/api/http'
import { send, setAntiforgeryToken } from '@/api/http'

/** Quién está conectado. No guarda tokens: la sesión es una cookie que JavaScript no puede leer. */
export const useSession = defineStore('session', () => {
  const current = ref<BrowserSession>()
  const user = computed(() => current.value?.user ?? null)

  async function load(): Promise<ApiResult<BrowserSession>> {
    const result = await send<BrowserSession>('GET', '/api/session')
    current.value = result.data
    if (result.data) setAntiforgeryToken(result.data.antiforgeryToken)
    return result
  }

  async function login(email: string, password: string): Promise<ApiResult<BrowserLogin>> {
    const result = await send<BrowserLogin>('POST', '/api/session', { email, password })
    if (result.data && !result.data.requiresTwoFactor) await load()
    return result
  }

  async function loginTwoFactor(twoFactorToken: string, code: string, isRecoveryCode: boolean): Promise<ApiResult<void>> {
    const result = await send('POST', '/api/session/2fa', { twoFactorToken, code, isRecoveryCode })
    if (!result.problem) await load()
    return result
  }

  async function logout(): Promise<ApiResult<void>> {
    const result = await send('DELETE', '/api/session')
    await load()
    return result
  }

  return { current, user, load, login, loginTwoFactor, logout }
})
