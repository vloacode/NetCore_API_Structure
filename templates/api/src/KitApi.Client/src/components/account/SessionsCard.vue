<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import type { DeviceSession } from '@/api/account'
import { send } from '@/api/http'
import { problemMessage } from '@/api/problem'
import { useSession } from '@/stores/session'
import { useToasts } from '@/stores/toasts'

const session = useSession()
const toasts = useToasts()
const router = useRouter()
const devices = ref<DeviceSession[]>([])

onMounted(load)

async function load() {
  devices.value = (await send<DeviceSession[]>('GET', '/api/account/sessions')).data ?? []
}

async function close(id: string) {
  const { problem } = await send('DELETE', `/api/account/sessions/${id}`)
  toasts.show(problem ? problemMessage(problem) : 'Sesión cerrada.', problem ? 'error' : 'success')
  await load()
}

async function closeAll() {
  const { problem } = await send('POST', '/api/account/logout-all')
  if (problem) {
    toasts.show(problemMessage(problem), 'error')
    return
  }
  await session.load()
  await router.push({ name: 'login' })
}
</script>

<template>
  <section aria-labelledby="sessions-title">
    <h2
      id="sessions-title"
      class="h4"
    >
      Sesiones abiertas
    </h2>
    <ul class="list-group mb-3">
      <li
        v-for="device in devices"
        :key="device.id"
        class="list-group-item d-flex justify-content-between align-items-start gap-3"
      >
        <div class="text-break">
          <strong v-if="device.id === session.current?.sessionId">Esta sesión · </strong>
          {{ device.userAgent || 'Dispositivo desconocido' }}
          <div class="form-text">
            {{ new Date(device.lastActivityAt).toLocaleString() }} · {{ device.ipAddress }}
          </div>
        </div>
        <button
          v-if="device.id !== session.current?.sessionId"
          type="button"
          class="btn btn-outline-danger btn-sm"
          :aria-label="`Cerrar la sesión de ${device.userAgent || 'dispositivo desconocido'}`"
          @click="close(device.id)"
        >
          Cerrar
        </button>
      </li>
    </ul>
    <button
      type="button"
      class="btn btn-outline-danger"
      @click="closeAll"
    >
      Cerrar todas, también esta
    </button>
  </section>
</template>
