/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** API address used in production builds (e.g. https://ollamaapp-api.<env>.westeurope.azurecontainerapps.io). Empty = same origin. */
  readonly VITE_API_BASE_URL?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
