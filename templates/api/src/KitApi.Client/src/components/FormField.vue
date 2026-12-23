<script setup lang="ts">
import { computed, inject, onUnmounted, useId } from 'vue'
import { formKey } from './formKey'

/** Campo de texto accesible: etiqueta, ayuda y error enlazados al input. `name` es la propiedad del JSON que valida la API. */
defineOptions({ inheritAttrs: false })
const props = defineProps<{ name: string; label: string; hint?: string }>()
const model = defineModel<string>({ required: true })

const id = useId()
const form = inject(formKey)
const error = computed(() => form?.errors.value[props.name])
const describedBy = computed(() => [props.hint && `${id}-hint`, error.value && `${id}-error`].filter(Boolean).join(' ') || undefined)

form?.fields.add(props.name)
onUnmounted(() => form?.fields.delete(props.name))
</script>

<template>
  <div class="mb-3">
    <label
      class="form-label"
      :for="id"
    >{{ label }}</label>
    <input
      :id="id"
      v-model="model"
      v-bind="$attrs"
      class="form-control"
      :class="{ 'is-invalid': error }"
      :name="name"
      :aria-invalid="!!error"
      :aria-describedby="describedBy"
    >
    <div
      v-if="hint"
      :id="`${id}-hint`"
      class="form-text"
    >
      {{ hint }}
    </div>
    <div
      v-if="error"
      :id="`${id}-error`"
      class="invalid-feedback"
    >
      {{ error }}
    </div>
  </div>
</template>
