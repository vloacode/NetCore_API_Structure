<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
import AppToasts from '@/components/AppToasts.vue'
import { appName } from '@/router'
//#if (security)
import UserMenu from '@/components/account/UserMenu.vue'
import { useSession } from '@/stores/session'

const session = useSession()
//#endif
</script>

<template>
  <a
    class="skip-link btn btn-primary"
    href="#main"
  >Saltar al contenido</a>

  <header>
    <nav
      class="navbar navbar-expand bg-body-tertiary border-bottom"
      aria-label="Principal"
    >
      <div class="container">
        <RouterLink
          class="navbar-brand"
          to="/"
        >{{ appName }}</RouterLink>
        <ul class="navbar-nav me-auto">
          <!-- Entidades de negocio: una línea por entidad (REGISTRO de kit-entity). -->
        </ul>
        //#if (security)
        <UserMenu />
        //#endif
      </div>
    </nav>
  </header>

  <main
    id="main"
    class="container py-4"
    tabindex="-1"
  >
    //#if (security)
    <p
      v-if="session.current?.twoFactorRequired"
      class="alert alert-warning"
    >
      Eres administrador: activa la verificación en dos pasos en
      <RouterLink
        class="alert-link"
        to="/account"
      >Mi cuenta</RouterLink> para usar tus permisos.
    </p>
    //#endif
    <RouterView />
  </main>

  <AppToasts />
</template>
