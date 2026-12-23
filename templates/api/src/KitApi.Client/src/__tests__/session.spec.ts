import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import axe from 'axe-core'

import App from '@/App.vue'
import { router } from '@/router'

window.scrollTo = () => {}

const ana = { id: 1, email: 'ana@test.local', firstName: 'Ana', lastName: null, phoneNumber: null, twoFactorEnabled: false, roles: [], permissions: [] }

/** API falsa: el estado de la sesión y las respuestas que cada test cambia. */
let signedIn = false
let replies: Record<string, () => Response> = {}
let requests: Request[] = []

beforeEach(() => {
  signedIn = false
  requests = []
  replies = {
    'GET /api/session': () => Response.json({ user: signedIn ? ana : null, sessionId: 's1', twoFactorRequired: false, antiforgeryToken: signedIn ? 'token-ana' : 'token-anon' }),
    'POST /api/session': () => {
      signedIn = true
      return Response.json({ requiresTwoFactor: false, twoFactorToken: null })
    },
    'DELETE /api/session': () => {
      signedIn = false
      return new Response(null, { status: 204 })
    },
    'GET /api/account/2fa': () => Response.json({ isEnabled: false, recoveryCodesLeft: 0 }),
    'GET /api/account/sessions': () => Response.json([{ id: 's1', lastActivityAt: '2026-01-01T00:00:00Z', expiresAt: '2026-01-08T00:00:00Z', ipAddress: '::1', userAgent: 'Vitest' }]),
  }
  vi.stubGlobal('fetch', async (request: Request) => {
    requests.push(request)
    const reply = replies[`${request.method} ${new URL(request.url).pathname}`]
    return reply ? reply() : new Response(null, { status: 404 })
  })
})

async function open(path: string) {
  document.body.innerHTML = '<div id="app"></div>'
  const pinia = createPinia()
  setActivePinia(pinia)
  await router.replace('/ruta-neutra')   // el router es uno solo para todos los tests
  await router.push(path)
  const wrapper = mount(App, { attachTo: '#app', global: { plugins: [pinia, router] } })
  await flushPromises()
  return wrapper
}

async function signIn(wrapper: Awaited<ReturnType<typeof open>>) {
  await wrapper.get('input[name=email]').setValue('ana@test.local')
  await wrapper.get('input[name=password]').setValue('Secreta#123')
  await wrapper.get('form').trigger('submit')
  await vi.waitFor(() => expect(requests.some((r) => r.method === 'POST')).toBe(true))
  await flushPromises()
}

describe('sesión', () => {
  it('sin sesión pide entrar y después vuelve a la página pedida', async () => {
    const wrapper = await open('/account')
    expect(router.currentRoute.value.name).toBe('login')

    await signIn(wrapper)

    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/account'))
    wrapper.unmount()
  })

  it.each(['//evil.example', '/\\evil.example', 'https://evil.example'])('no redirige fuera de la app: %s', async (redirect) => {
    const wrapper = await open(`/login?redirect=${encodeURIComponent(redirect)}`)
    await signIn(wrapper)
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/'))
    wrapper.unmount()
  })

  it('envía el token antiforgery de la sesión actual en cada escritura', async () => {
    const wrapper = await open('/login')
    await signIn(wrapper)
    await vi.waitFor(() => expect(wrapper.text()).toContain('Cerrar sesión'))
    await wrapper.findAll('button').find((b) => b.text() === 'Cerrar sesión')!.trigger('click')
    await flushPromises()

    expect(requests.find((r) => r.method === 'POST')!.headers.get('X-XSRF-TOKEN')).toBe('token-anon')
    expect(requests.find((r) => r.method === 'DELETE')!.headers.get('X-XSRF-TOKEN')).toBe('token-ana')
  })

  it('un 401 en cualquier llamada lleva a entrar', async () => {
    signedIn = true
    replies['GET /api/account/2fa'] = () => {
      signedIn = false
      return new Response(null, { status: 401 })
    }
    const wrapper = await open('/account')
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('login'))
    wrapper.unmount()
  })

  it('no guarda nada de la sesión en el almacenamiento del navegador', async () => {
    const wrapper = await open('/login')
    await signIn(wrapper)
    expect(JSON.stringify([{ ...localStorage }, { ...sessionStorage }])).not.toMatch(/token|ana@test/)
    wrapper.unmount()
  })

  it('quita el token del enlace de la barra de direcciones', async () => {
    const wrapper = await open('/reset-password?email=ana@test.local&token=secreto')
    await vi.waitFor(() => expect(router.currentRoute.value.fullPath).toBe('/reset-password'))
    replies['POST /api/auth/reset-password'] = () => new Response(null, { status: 204 })
    await wrapper.get('input[name=newPassword]').setValue('Nueva#Pass98765')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(await requests.find((r) => r.method === 'POST')!.json()).toMatchObject({ email: 'ana@test.local', token: 'secreto' })
    wrapper.unmount()
  })

  it('muestra cada error de la API junto a su campo', async () => {
    replies['POST /api/session'] = () => Response.json({ title: 'Uno o más campos no son válidos.', status: 400, errors: { email: ['Email no válido.'] } }, { status: 400 })
    const wrapper = await open('/login')
    await signIn(wrapper)
    const input = wrapper.get('input[name=email]')
    expect(input.attributes('aria-invalid')).toBe('true')
    expect(document.getElementById(input.attributes('aria-describedby')!)?.textContent).toContain('Email no válido.')
    wrapper.unmount()
  })
})

describe('accesibilidad de las pantallas de cuenta', () => {
  it.each(['/login', '/register', '/forgot-password', '/reset-password', '/confirm-email', '/account'])('%s no tiene violaciones de axe', async (path) => {
    signedIn = path === '/account'
    const wrapper = await open(path)
    const result = await axe.run(document.body, { rules: { 'color-contrast': { enabled: false } } })
    expect(result.violations.map((v) => `${v.id}: ${v.help}`)).toEqual([])
    wrapper.unmount()
  })
})
