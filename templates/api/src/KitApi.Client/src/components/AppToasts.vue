<script setup lang="ts">
import { computed } from 'vue'
import { useToasts } from '@/stores/toasts'

const toasts = useToasts()
const errors = computed(() => toasts.items.filter((t) => t.kind === 'error'))
const notices = computed(() => toasts.items.filter((t) => t.kind !== 'error'))
</script>

<template>
  <div class="toast-container position-fixed bottom-0 end-0 p-3">
    <!-- Dos regiones vivas siempre presentes: así los lectores de pantalla anuncian cada mensaje nuevo. -->
    <div
      role="alert"
      aria-atomic="true"
    >
      <div
        v-for="t in errors"
        :key="t.id"
        class="toast show align-items-center text-bg-danger border-0"
      >
        <div class="d-flex">
          <div class="toast-body">
            {{ t.text }}
          </div>
          <button
            type="button"
            class="btn-close btn-close-white me-2 m-auto"
            aria-label="Cerrar mensaje"
            @click="toasts.dismiss(t.id)"
          />
        </div>
      </div>
    </div>
    <div
      role="status"
      aria-live="polite"
      aria-atomic="true"
    >
      <div
        v-for="t in notices"
        :key="t.id"
        class="toast show align-items-center text-bg-success border-0"
      >
        <div class="d-flex">
          <div class="toast-body">
            {{ t.text }}
          </div>
          <button
            type="button"
            class="btn-close btn-close-white me-2 m-auto"
            aria-label="Cerrar mensaje"
            @click="toasts.dismiss(t.id)"
          />
        </div>
      </div>
    </div>
  </div>
</template>
