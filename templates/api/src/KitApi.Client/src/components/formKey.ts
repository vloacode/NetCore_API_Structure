import type { ComputedRef, InjectionKey } from 'vue'

/** Lo que AppForm comparte con sus FormField: los errores por campo y los nombres que ya se muestran. */
export const formKey: InjectionKey<{ errors: ComputedRef<Record<string, string>>; fields: Set<string> }> = Symbol('form')
