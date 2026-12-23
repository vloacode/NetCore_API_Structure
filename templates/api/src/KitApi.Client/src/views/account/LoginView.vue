<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import AppForm from '@/components/AppForm.vue'
import FormField from '@/components/FormField.vue'
import { useSession } from '@/stores/session'

const session = useSession()
const route = useRoute()
const router = useRouter()

const email = ref('')
const password = ref('')
const twoFactorToken = ref('')
const code = ref('')
const isRecoveryCode = ref(false)

async function login() {
  const result = await session.login(email.value, password.value)
  if (result.data?.requiresTwoFactor) twoFactorToken.value = result.data.twoFactorToken ?? ''
  else if (result.data) await enter()
  password.value = ''
  return result
}

async function verify() {
  const result = await session.loginTwoFactor(twoFactorToken.value, code.value, isRecoveryCode.value)
  if (!result.problem) await enter()
  else if (result.problem.code === 'Auth.InvalidTwoFactorToken') twoFactorToken.value = ''   // venció: pedir la contraseña otra vez
  return result
}

/** Vuelve a la página que pidió entrar. Solo rutas de esta app: un enlace no puede mandar a otro sitio. */
async function enter() {
  const target = route.query.redirect
  await router.replace(typeof target === 'string' && /^\/(?![/\\])/.test(target) ? target : '/')
}
</script>

<template>
  <div class="narrow">
    <template v-if="!twoFactorToken">
      <h1>Entrar</h1>
      <AppForm
        key="password"
        submit-text="Entrar"
        :action="login"
      >
        <FormField
          v-model="email"
          name="email"
          label="Email"
          type="email"
          autocomplete="username"
          required
        />
        <FormField
          v-model="password"
          name="password"
          label="Contraseña"
          type="password"
          autocomplete="current-password"
          required
        />
      </AppForm>
      <p class="mt-3 mb-1">
        <RouterLink to="/forgot-password">
          Olvidé mi contraseña
        </RouterLink>
      </p>
      <p>
        <RouterLink to="/register">
          Crear una cuenta
        </RouterLink>
      </p>
    </template>

    <template v-else>
      <h1>Verificación en dos pasos</h1>
      <AppForm
        key="code"
        submit-text="Verificar"
        :action="verify"
      >
        <FormField
          v-model="code"
          name="code"
          :label="isRecoveryCode ? 'Código de recuperación' : 'Código de tu app autenticadora'"
          :inputmode="isRecoveryCode ? 'text' : 'numeric'"
          autocomplete="one-time-code"
          required
        />
      </AppForm>
      <button
        type="button"
        class="btn btn-link px-0 mt-3"
        @click="isRecoveryCode = !isRecoveryCode"
      >
        {{ isRecoveryCode ? 'Usar mi app autenticadora' : 'Usar un código de recuperación' }}
      </button>
    </template>
  </div>
</template>
