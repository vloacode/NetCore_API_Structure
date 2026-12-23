<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { encode } from 'uqr'
import type { RecoveryCodes, TwoFactorSetup, TwoFactorStatus } from '@/api/account'
import type { ApiResult } from '@/api/http'
import { send } from '@/api/http'
import { problemMessage } from '@/api/problem'
import AppForm from '@/components/AppForm.vue'
import FormField from '@/components/FormField.vue'
import { useSession } from '@/stores/session'
import { useToasts } from '@/stores/toasts'

const session = useSession()
const toasts = useToasts()

const status = ref<TwoFactorStatus>()
const setup = ref<TwoFactorSetup>()
const recoveryCodes = ref<string[]>([])
const code = ref('')
const password = ref('')
const pending = ref<'regenerate' | 'disable'>()   // acción que espera la contraseña

// El QR se dibuja aquí: la clave no se envía a ningún servicio externo.
const qr = computed(() => {
  if (!setup.value) return undefined
  const { data, size } = encode(setup.value.authenticatorUri, { border: 4 })
  return { size, path: data.flatMap((row, y) => row.map((dark, x) => (dark ? `M${x} ${y}h1v1h-1z` : ''))).join('') }
})

onMounted(loadStatus)

async function loadStatus() {
  status.value = (await send<TwoFactorStatus>('GET', '/api/account/2fa')).data
}

async function start() {
  const { data, problem } = await send<TwoFactorSetup>('POST', '/api/account/2fa/setup')
  if (problem) toasts.show(problemMessage(problem), 'error')
  else setup.value = data
}

async function enable() {
  const result = await send<RecoveryCodes>('POST', '/api/account/2fa/enable', { code: code.value })
  await showCodes(result)
  return result
}

async function regenerate() {
  const result = await send<RecoveryCodes>('POST', '/api/account/2fa/recovery-codes', { password: password.value })
  await showCodes(result)
  return result
}

async function disable() {
  const result = await send('POST', '/api/account/2fa/disable', { password: password.value })
  if (!result.problem) {
    toasts.show('Verificación en dos pasos desactivada.')
    await refresh([])
  }
  return result
}

async function showCodes(result: ApiResult<RecoveryCodes>) {
  if (result.data) await refresh(result.data.recoveryCodes)
}

async function refresh(codes: string[]) {
  recoveryCodes.value = codes
  setup.value = undefined
  code.value = ''
  password.value = ''
  pending.value = undefined
  await Promise.all([loadStatus(), session.load()])   // los permisos del administrador dependen de la 2FA
}
</script>

<template>
  <section aria-labelledby="two-factor-title">
    <h2
      id="two-factor-title"
      class="h4"
    >
      Verificación en dos pasos
    </h2>

    <div role="status">
      <div
        v-if="recoveryCodes.length"
        class="alert alert-warning"
      >
        <p>
          Guarda estos códigos en un lugar seguro. Cada uno sirve una sola vez para entrar si pierdes tu teléfono, y
          <strong>no se volverán a mostrar</strong>.
        </p>
        <ul class="font-monospace mb-0">
          <li
            v-for="item in recoveryCodes"
            :key="item"
          >
            {{ item }}
          </li>
        </ul>
      </div>
    </div>

    <template v-if="status?.isEnabled">
      <p>Está activa. Te quedan {{ status.recoveryCodesLeft }} códigos de recuperación.</p>
      <div class="d-flex flex-wrap gap-2 mb-3">
        <button
          type="button"
          class="btn btn-outline-primary"
          :aria-pressed="pending === 'regenerate'"
          @click="pending = 'regenerate'"
        >
          Generar códigos nuevos
        </button>
        <button
          type="button"
          class="btn btn-outline-danger"
          :aria-pressed="pending === 'disable'"
          @click="pending = 'disable'"
        >
          Desactivar
        </button>
      </div>
      <AppForm
        v-if="pending"
        :key="pending"
        :submit-text="pending === 'disable' ? 'Desactivar verificación' : 'Generar códigos'"
        :action="pending === 'disable' ? disable : regenerate"
      >
        <FormField
          v-model="password"
          name="password"
          label="Contraseña"
          type="password"
          autocomplete="current-password"
          required
        />
      </AppForm>
    </template>

    <template v-else-if="setup && qr">
      <p>Escanea el código con tu app autenticadora y escribe los 6 dígitos que te muestre.</p>
      <svg
        class="qr"
        role="img"
        aria-label="Código QR para la app autenticadora"
        :viewBox="`0 0 ${qr.size} ${qr.size}`"
      >
        <rect
          width="100%"
          height="100%"
          fill="#fff"
        />
        <path
          :d="qr.path"
          fill="#000"
        />
      </svg>
      <p>¿No puedes escanearlo? Escribe esta clave: <code>{{ setup.sharedKey }}</code></p>
      <AppForm
        submit-text="Activar"
        :action="enable"
      >
        <FormField
          v-model="code"
          name="code"
          label="Código"
          inputmode="numeric"
          autocomplete="one-time-code"
          required
        />
      </AppForm>
    </template>

    <template v-else-if="status">
      <p>Además de tu contraseña, pide un código de tu teléfono al entrar.</p>
      <button
        type="button"
        class="btn btn-primary"
        @click="start"
      >
        Configurar
      </button>
    </template>
  </section>
</template>
