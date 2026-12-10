<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
import AppToasts from '@/components/AppToasts.vue'
import { appName } from '@/router'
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
      </div>
    </nav>
  </header>

  <main
    id="main"
    class="container py-4"
    tabindex="-1"
  >
    <RouterView />
  </main>

  <AppToasts />
</template>
