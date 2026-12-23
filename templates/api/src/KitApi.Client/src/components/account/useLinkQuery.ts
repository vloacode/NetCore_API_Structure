import { useRoute, useRouter } from 'vue-router'

/** Lee los datos de un enlace de email y los quita de la barra de direcciones: el token no queda en el historial. */
export function useLinkQuery(): Record<string, string> {
  const route = useRoute()
  const values = Object.fromEntries(Object.entries(route.query).map(([key, value]) => [key, String(value ?? '')]))
  void useRouter().replace({ path: route.path })
  return values
}
