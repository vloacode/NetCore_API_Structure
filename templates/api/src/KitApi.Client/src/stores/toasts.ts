import { defineStore } from 'pinia'
import { ref } from 'vue'

export type ToastKind = 'success' | 'error' | 'info'

export interface Toast {
  id: number
  kind: ToastKind
  text: string
}

/** Mensajes breves al usuario. Los errores se anuncian de inmediato (role="alert") y no se ocultan solos. */
export const useToasts = defineStore('toasts', () => {
  const items = ref<Toast[]>([])
  let next = 1

  function show(text: string, kind: ToastKind = 'success') {
    const toast = { id: next++, kind, text }
    items.value.push(toast)
    if (kind !== 'error') setTimeout(() => dismiss(toast.id), 6000)
  }

  function dismiss(id: number) {
    items.value = items.value.filter((t) => t.id !== id)
  }

  return { items, show, dismiss }
})
