<script setup lang="ts">
import { useRoute, useRouter } from 'vue-router'
import { send } from '@/api/http'
import AppForm from '@/components/AppForm.vue'
import { useLinkQuery } from '@/components/account/useLinkQuery'
import { useSession } from '@/stores/session'
import { useToasts } from '@/stores/toasts'

/** Enlaces de "confirma tu email" y "confirma tu email nuevo". Pide un clic: los filtros de correo abren los enlaces solos. */
const props = defineProps<{ endpoint: string }>()

const link = useLinkQuery()
const route = useRoute()
const router = useRouter()
const session = useSession()
const toasts = useToasts()

async function confirm() {
  const result = await send('POST', props.endpoint, link)
  if (!result.problem) {
    await session.load()
    toasts.show('Email confirmado.')
    await router.push({ name: 'login' })
  }
  return result
}
</script>

<template>
  <div class="narrow">
    <h1>{{ route.meta.title }}</h1>
    <AppForm
      submit-text="Confirmar"
      :action="confirm"
    >
      <p>
        Pulsa el botón para confirmar<span v-if="link.newEmail"> {{ link.newEmail }}</span>.
      </p>
    </AppForm>
  </div>
</template>
