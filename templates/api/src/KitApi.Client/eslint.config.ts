import { globalIgnores } from 'eslint/config'
import { defineConfigWithVueTs, vueTsConfigs } from '@vue/eslint-config-typescript'
import pluginVue from 'eslint-plugin-vue'
import pluginVueA11y from 'eslint-plugin-vuejs-accessibility'
import pluginOxlint from 'eslint-plugin-oxlint'

export default defineConfigWithVueTs(
  { name: 'app/files-to-lint', files: ['**/*.{ts,mts,tsx,vue}'] },
  globalIgnores(['**/dist/**', '**/coverage/**', 'src/api/schema.d.ts']),
  pluginVue.configs['flat/recommended'],
  vueTsConfigs.recommended,
  // Accesibilidad (WCAG 2.2 AA, standards/15): etiquetas, roles, alt, foco.
  ...pluginVueA11y.configs['flat/recommended'],
  // FormField enlaza la etiqueta con `for`; no hace falta además anidar el input.
  { name: 'app/labels', rules: { 'vuejs-accessibility/label-has-for': ['error', { required: { some: ['nesting', 'id'] } }] } },
  ...pluginOxlint.configs['flat/recommended'],
)
