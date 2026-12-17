import type { InjectionKey, Ref } from 'vue';

export const runInspectionHero: InjectionKey<Ref<string | null>> = Symbol('runInspectionHero');
