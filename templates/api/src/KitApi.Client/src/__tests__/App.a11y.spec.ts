import { describe, expect, it } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { createPinia } from 'pinia'
import axe from 'axe-core'

import App from '@/App.vue'
import { router } from '@/router'

// jsdom no implementa el scroll; el router lo usa al navegar.
window.scrollTo = () => {}

async function mountAt(path: string) {
  document.body.innerHTML = '<div id="app"></div>'
  router.push(path)
  await router.isReady()
  const wrapper = mount(App, { attachTo: '#app', global: { plugins: [createPinia(), router] } })
  await flushPromises()
  return wrapper
}

async function violations() {
  // jsdom no calcula colores: el contraste se revisa en el navegador (standards/15).
  const result = await axe.run(document.body, { rules: { 'color-contrast': { enabled: false } } })
  return result.violations.map((v) => `${v.id}: ${v.help}`)
}

describe('accesibilidad del layout', () => {
  it('la página de inicio no tiene violaciones de axe', async () => {
    const wrapper = await mountAt('/')
    expect(await violations()).toEqual([])
    wrapper.unmount()
  })

  it('la página 404 no tiene violaciones y pone el título', async () => {
    const wrapper = await mountAt('/no-existe')
    expect(await violations()).toEqual([])
    expect(document.title).toContain('Página no encontrada')
    wrapper.unmount()
  })

  it('tiene enlace para saltar al contenido y un solo main', async () => {
    const wrapper = await mountAt('/')
    expect(document.querySelector('a.skip-link')?.getAttribute('href')).toBe('#main')
    expect(document.querySelectorAll('main')).toHaveLength(1)
    wrapper.unmount()
  })
})
