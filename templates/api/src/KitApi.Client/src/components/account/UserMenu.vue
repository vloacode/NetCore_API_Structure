<script setup lang="ts">
import { RouterLink, useRouter } from 'vue-router'
import { problemMessage } from '@/api/problem'
import { useSession } from '@/stores/session'
import { useToasts } from '@/stores/toasts'

const session = useSession()
const toasts = useToasts()
const router = useRouter()

async function logout() {
  const { problem } = await session.logout()
  if (problem) toasts.show(problemMessage(problem), 'error')
  else await router.push({ name: 'login' })
}
</script>

<template>
  <ul class="navbar-nav">
    <template v-if="session.user">
      <li class="nav-item">
        <RouterLink
          class="nav-link"
          to="/account"
        >
          Mi cuenta
        </RouterLink>
      </li>
      <li class="nav-item">
        <button
          type="button"
          class="btn btn-link nav-link"
          @click="logout"
        >
          Cerrar sesión
        </button>
      </li>
    </template>
    <li
      v-else
      class="nav-item"
    >
      <RouterLink
        class="nav-link"
        to="/login"
      >
        Entrar
      </RouterLink>
    </li>
  </ul>
</template>
