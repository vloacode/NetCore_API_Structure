<script setup lang="ts">
import { ref } from 'vue'
import { send } from '@/api/http'
import AppForm from '@/components/AppForm.vue'
import FormField from '@/components/FormField.vue'

const email = ref('')
const sent = ref(false)

async function request() {
  const result = await send('POST', '/api/auth/forgot-password', { email: email.value })
  sent.value = !result.problem
  return result
}
</script>

<template>
  <div class="narrow">
    <h1>Recuperar contraseña</h1>
    <p
      v-if="sent"
      role="status"
    >
      Si ese email tiene una cuenta, recibirás un enlace para definir una contraseña nueva.
    </p>
    <AppForm
      v-else
      submit-text="Enviar enlace"
      :action="request"
    >
      <FormField
        v-model="email"
        name="email"
        label="Email"
        type="email"
        autocomplete="username"
        required
      />
    </AppForm>
  </div>
</template>
