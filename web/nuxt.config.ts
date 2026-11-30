// https://nuxt.com/docs/api/configuration/nuxt-config

// Setzt data-theme am <html>, bevor etwas gerendert wird (kein Flackern).
// Gleiche Logik wie resolveTheme() in app/utils/theme.ts.
const themeBootScript = `(function(){try{var s=localStorage.getItem('athena-theme');var t=(s==='light'||s==='dark')?s:(window.matchMedia('(prefers-color-scheme: light)').matches?'light':'dark');document.documentElement.setAttribute('data-theme',t);}catch(e){document.documentElement.setAttribute('data-theme','dark');}})();`

export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  devtools: { enabled: true },

  modules: ['@nuxt/eslint', '@nuxtjs/i18n'],

  css: [
    '@fontsource-variable/inter',
    '@fontsource-variable/space-grotesk',
    '~/assets/styles/tokens.css',
    '~/assets/styles/base.scss'
  ],

  app: {
    head: {
      htmlAttrs: { lang: 'de' },
      script: [{ innerHTML: themeBootScript, tagPosition: 'head' }]
    }
  },

  i18n: {
    defaultLocale: 'de',
    strategy: 'no_prefix',
    locales: [{ code: 'de', language: 'de-DE', name: 'Deutsch', file: 'de.json' }]
  },

  runtimeConfig: {
    // Nur serverseitig: Adresse der API fuer SSR-Aufrufe (Override: NUXT_API_INTERNAL_BASE).
    apiInternalBase: 'http://localhost:8081'
  },

  // Oeffentliche Seiten per SSR, geschuetzte Bereiche als SPA.
  routeRules: {
    '/studio': { ssr: false },
    '/studio/**': { ssr: false },
    '/konto': { ssr: false },
    '/konto/**': { ssr: false }
  },

  nitro: {
    // Nur in der Entwicklung: /api an die lokale API weiterleiten (in Produktion macht das der Proxy).
    devProxy: {
      '/api': { target: 'http://localhost:8081/api', changeOrigin: true }
    }
  }
})
