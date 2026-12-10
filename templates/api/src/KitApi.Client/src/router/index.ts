import { nextTick } from 'vue'
import { createRouter, createWebHistory } from 'vue-router'

import HomeView from '@/views/HomeView.vue'

export const appName = 'KitApi'

declare module 'vue-router' {
  interface RouteMeta {
    /** Título de la página: va en document.title y lo anuncian los lectores de pantalla al navegar. */
    title: string
  }
}

export const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    { path: '/', name: 'home', component: HomeView, meta: { title: 'Inicio' } },
    // Entidades de negocio: sus rutas se agregan aquí (REGISTRO de kit-entity).
    { path: '/:pathMatch(.*)*', name: 'not-found', component: () => import('@/views/NotFoundView.vue'), meta: { title: 'Página no encontrada' } },
  ],
  scrollBehavior: (_to, _from, saved) => saved ?? { top: 0 },
})

// Accesibilidad al navegar (WCAG 2.4.2 y 2.4.3): título de la pestaña y foco al contenido nuevo.
router.afterEach(async (to, from) => {
  document.title = `${to.meta.title} · ${appName}`
  if (from.matched.length === 0) return   // primera carga: el foco queda donde lo pone el navegador
  await nextTick()
  document.getElementById('main')?.focus()
})
