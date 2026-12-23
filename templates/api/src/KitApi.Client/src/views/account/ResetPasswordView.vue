<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { send } from '@/api/http'
import AppForm from '@/components/AppForm.vue'
import FormField from '@/components/FormField.vue'
import { passwordHint } from '@/components/account/passwordHint'
import { useLinkQuery } from '@/components/account/useLinkQuery'
import { useSession } from '@/stores/session'
import { useToasts } from '@/stores/toasts'

const link = useLinkQuery()
const router = useRouter()
const session = useSession()
const toasts = useToasts()
const newPassword = ref('')

async function reset() {
  const result = await send('POST', '/api/auth/reset-password', { email: link.email, token: link.token, newPassword: newPassword.value })
  if (!result.problem) {
    await session.load()   // el cambio cerró todas las sesiones
    toasts.show('Contraseña actualizada. Ya puedes entrar.')
    await router.push({ name: 'login' })
  }
  return result
}
</script>

<template>
  <div class="narrow">
    <h1>Definir contraseña</h1>
    <AppForm
      submit-text="Guardar contraseña"
      :action="reset"
    >
      <FormField
        v-model="newPassword"
        name="newPassword"
        label="Contraseña nueva"
        :hint="passwordHint"
        type="password"
        autocomplete="new-password"
        minlength="8"
        required
      />
    </AppForm>
  </div>
</template>
