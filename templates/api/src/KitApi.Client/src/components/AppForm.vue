<script setup lang="ts">
import { computed, provide, ref } from 'vue'
import type { ProblemDetails } from '@/api/problem'
import { fieldErrors, problemMessage } from '@/api/problem'
import { formKey } from './formKey'

/** Formulario con envío, estado ocupado y errores de la API: cada uno junto a su campo y el resto arriba. */
const props = defineProps<{ submitText: string; action: () => Promise<{ problem?: ProblemDetails }> }>()

const busy = ref(false)
const problem = ref<ProblemDetails>()
const fields = new Set<string>()
const errors = computed(() => fieldErrors(problem.value))
const otherErrors = computed(() => Object.entries(errors.value).filter(([name]) => !fields.has(name)).map(([, text]) => text))

provide(formKey, { errors, fields })

async function submit() {
  if (busy.value) return
  busy.value = true
  problem.value = undefined
  problem.value = (await props.action()).problem
  busy.value = false
}
</script>

<template>
  <form @submit.prevent="submit">
    <!-- Siempre presente: así los lectores de pantalla anuncian el error cuando aparece. -->
    <div role="alert">
      <div
        v-if="problem"
        class="alert alert-danger"
      >
        {{ problemMessage(problem) }}
        <ul
          v-if="otherErrors.length"
          class="mb-0"
        >
          <li
            v-for="text in otherErrors"
            :key="text"
          >
            {{ text }}
          </li>
        </ul>
      </div>
    </div>
    <slot />
    <button
      type="submit"
      class="btn btn-primary"
      :aria-disabled="busy"
    >
      {{ busy ? 'Enviando…' : submitText }}
    </button>
  </form>
</template>
