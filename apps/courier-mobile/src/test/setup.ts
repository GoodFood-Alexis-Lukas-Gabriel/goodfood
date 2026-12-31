import { cleanup } from '@testing-library/react'
import '@testing-library/jest-dom/vitest'
import { afterEach } from 'vitest'

// Sans les globales de Vitest, Testing Library ne démonte pas seul le rendu d'un test à l'autre.
afterEach(() => cleanup())
