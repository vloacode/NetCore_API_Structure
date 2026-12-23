<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { send } from '@/api/http'
import AppForm from '@/components/AppForm.vue'
import FormField from '@/components/FormField.vue'
import { passwordHint } from '@/components/account/passwordHint'

const email = ref('')
const password = ref('')
const firstName = ref('')
const lastName = ref('')
const sent = ref(false)

async function register() {
  const result = await send('POST', '/api/auth/register', {
    email: email.value, password: password.value, firstName: firstName.value, lastName: lastName.value,
  })
  sent.value = !result.problem
  return result
}
</script>

<template>
  <div class="narrow">
    <h1>Crear una cuenta</h1>
    <!-- Mismo mensaje exista o no el email: la pantalla tampoco lo delata. -->
    <p
      v-if="sent"
      role="status"
    >
      Revisa tu email: te enviamos los pasos para continuar.
      <RouterLink to="/login">
        Ir a entrar
      </RouterLink>
    </p>
    <AppForm
      v-else
      submit-text="Crear cuenta"
      :action="register"
    >
      <FormField
        v-model="firstName"
        name="firstName"
        label="Nombre"
        autocomplete="given-name"
      />
      <FormField
        v-model="lastName"
        name="lastName"
        label="Apellidos"
        autocomplete="family-name"
      />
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
        :hint="passwordHint"
        type="password"
        autocomplete="new-password"
        minlength="8"
        required
      />
    </AppForm>
  </div>
</template>
