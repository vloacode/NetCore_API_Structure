<script setup lang="ts">
import { ref } from 'vue'
import { send } from '@/api/http'
import AppForm from '@/components/AppForm.vue'
import FormField from '@/components/FormField.vue'
import SessionsCard from '@/components/account/SessionsCard.vue'
import TwoFactorCard from '@/components/account/TwoFactorCard.vue'
import { passwordHint } from '@/components/account/passwordHint'
import { useSession } from '@/stores/session'
import { useToasts } from '@/stores/toasts'

const session = useSession()
const toasts = useToasts()

const firstName = ref(session.user?.firstName ?? '')
const lastName = ref(session.user?.lastName ?? '')
const phoneNumber = ref(session.user?.phoneNumber ?? '')
const newEmail = ref('')
const emailPassword = ref('')
const currentPassword = ref('')
const newPassword = ref('')

async function saveProfile() {
  const result = await send('PUT', '/api/account/me', {
    firstName: firstName.value, lastName: lastName.value, phoneNumber: phoneNumber.value || null,
  })
  if (!result.problem) {
    toasts.show('Datos guardados.')
    await session.load()
  }
  return result
}

async function changeEmail() {
  const result = await send('POST', '/api/account/change-email', { newEmail: newEmail.value, currentPassword: emailPassword.value })
  if (!result.problem) {
    toasts.show(`Te enviamos un enlace a ${newEmail.value} para confirmar el cambio.`)
    newEmail.value = emailPassword.value = ''
  }
  return result
}

async function changePassword() {
  const result = await send('POST', '/api/account/change-password', { currentPassword: currentPassword.value, newPassword: newPassword.value })
  if (!result.problem) {
    toasts.show('Contraseña cambiada. Cerramos tus otras sesiones.')
    currentPassword.value = newPassword.value = ''
    await session.load()
  }
  return result
}
</script>

<template>
  <h1>Mi cuenta</h1>
  <p>{{ session.user?.email }}</p>
  <div class="narrow d-grid gap-5">
    <section aria-labelledby="profile-title">
      <h2
        id="profile-title"
        class="h4"
      >
        Datos personales
      </h2>
      <AppForm
        submit-text="Guardar"
        :action="saveProfile"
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
          v-model="phoneNumber"
          name="phoneNumber"
          label="Teléfono"
          type="tel"
          autocomplete="tel"
        />
      </AppForm>
    </section>

    <TwoFactorCard />

    <section aria-labelledby="password-title">
      <h2
        id="password-title"
        class="h4"
      >
        Cambiar contraseña
      </h2>
      <AppForm
        submit-text="Cambiar contraseña"
        :action="changePassword"
      >
        <FormField
          v-model="currentPassword"
          name="currentPassword"
          label="Contraseña actual"
          type="password"
          autocomplete="current-password"
          required
        />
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
    </section>

    <section aria-labelledby="email-title">
      <h2
        id="email-title"
        class="h4"
      >
        Cambiar email
      </h2>
      <AppForm
        submit-text="Enviar enlace de confirmación"
        :action="changeEmail"
      >
        <FormField
          v-model="newEmail"
          name="newEmail"
          label="Email nuevo"
          type="email"
          autocomplete="email"
          required
        />
        <FormField
          v-model="emailPassword"
          name="currentPassword"
          label="Contraseña actual"
          type="password"
          autocomplete="current-password"
          required
        />
      </AppForm>
    </section>

    <SessionsCard />
  </div>
</template>
