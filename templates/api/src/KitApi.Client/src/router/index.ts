import { nextTick } from 'vue'
import { createRouter, createWebHistory } from 'vue-router'

import HomeView from '@/views/HomeView.vue'
//#if (security)
import { onSessionLost } from '@/api/http'
import { problemMessage } from '@/api/problem'
import { useSession } from '@/stores/session'
import { useToasts } from '@/stores/toasts'
//#endif

export const appName = 'KitApi'

declare module 'vue-router' {
  interface RouteMeta {
    /** Título de la página: va en document.title y lo anuncian los lectores de pantalla al navegar. */
    title: string
    //#if (security)
    /** Se puede ver sin sesión. Sin esto, la ruta pide entrar: cerrado por defecto, igual que la API. */
    public?: boolean
    //#endif
  }
}

export const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    { path: '/', name: 'home', component: HomeView, meta: { title: 'Inicio' } },
    //#if (security)
    { path: '/login', name: 'login', component: () => import('@/views/account/LoginView.vue'), meta: { title: 'Entrar', public: true } },
    { path: '/register', component: () => import('@/views/account/RegisterView.vue'), meta: { title: 'Crear una cuenta', public: true } },
    { path: '/forgot-password', component: () => import('@/views/account/ForgotPasswordView.vue'), meta: { title: 'Recuperar contraseña', public: true } },
    { path: '/account', component: () => import('@/views/account/AccountView.vue'), meta: { title: 'Mi cuenta' } },
    // Enlaces de los emails (AccountEmails.cs).
    { path: '/reset-password', component: () => import('@/views/account/ResetPasswordView.vue'), meta: { title: 'Definir contraseña', public: true } },
    { path: '/confirm-email', component: () => import('@/views/account/ConfirmLinkView.vue'), props: { endpoint: '/api/auth/confirm-email' }, meta: { title: 'Confirmar email', public: true } },
    { path: '/confirm-email-change', component: () => import('@/views/account/ConfirmLinkView.vue'), props: { endpoint: '/api/auth/confirm-email-change' }, meta: { title: 'Confirmar email nuevo', public: true } },
    //#endif
    // Entidades de negocio: sus rutas se agregan aquí (REGISTRO de kit-entity).
    {
      path: '/:pathMatch(.*)*',
      name: 'not-found',
      component: () => import('@/views/NotFoundView.vue'),
      //#if (security)
      meta: { title: 'Página no encontrada', public: true },
      //#else
      meta: { title: 'Página no encontrada' },
      //#endif
    },
  ],
  scrollBehavior: (_to, _from, saved) => saved ?? { top: 0 },
})

//#if (security)
// Solo decide qué pantalla mostrar: los datos los protege la API en cada request.
router.beforeEach(async (to) => {
  const session = useSession()
  if (!session.current) {
    const { problem } = await session.load()
    if (problem) useToasts().show(problemMessage(problem), 'error')
  }
  if (!to.meta.public && !session.user) return { name: 'login', query: { redirect: to.fullPath } }
  if (to.name === 'login' && session.user) return { name: 'home' }
})

onSessionLost(async () => {
  await useSession().load()
  const { meta, fullPath } = router.currentRoute.value
  if (!meta.public) await router.push({ name: 'login', query: { redirect: fullPath } })
})

//#endif
// Accesibilidad al navegar (WCAG 2.4.2 y 2.4.3): título de la pestaña y foco al contenido nuevo.
router.afterEach(async (to, from) => {
  document.title = `${to.meta.title} · ${appName}`
  if (from.matched.length === 0) return   // primera carga: el foco queda donde lo pone el navegador
  await nextTick()
  document.getElementById('main')?.focus()
})
