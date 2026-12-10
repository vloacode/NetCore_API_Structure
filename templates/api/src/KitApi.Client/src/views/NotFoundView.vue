<script setup lang="ts">
import { RouterLink } from 'vue-router'
</script>

<template>
  <h1>Página no encontrada</h1>
  <p>La dirección no existe o ya no está disponible.</p>
  <RouterLink
    to="/"
    class="btn btn-primary"
  >Ir al inicio</RouterLink>
</template>
