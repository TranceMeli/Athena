// https://nuxt.com/docs/api/configuration/nuxt-config

// Sets data-theme on <html> before anything is rendered (no flicker).
// Same logic as resolveTheme() in app/utils/theme.ts and preferenceAttributes() in app/utils/preferences.ts.
const themeBootScript = `(function(){var d=document.documentElement;try{var s=localStorage.getItem('athena-theme');var t=(s==='light'||s==='dark')?s:(window.matchMedia('(prefers-color-scheme: light)').matches?'light':'dark');d.setAttribute('data-theme',t);}catch(e){d.setAttribute('data-theme','dark');}try{var p=JSON.parse(localStorage.getItem('athena-prefs')||'{}');if(p.reduceMotion===true){d.setAttribute('data-motion','reduce');}if(p.textSize==='large'||p.textSize==='xlarge'){d.setAttribute('data-text-size',p.textSize);}if(p.highContrast===true){d.setAttribute('data-contrast','high');}}catch(e){}})();`

export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  devtools: { enabled: true },

  // 3000 is often taken by other local apps; ATHENA's dev server uses 3100.
  devServer: { port: 3100 },

  modules: ['@nuxt/eslint', '@nuxtjs/i18n'],

  css: [
    '@fontsource-variable/inter',
    '@fontsource-variable/space-grotesk',
    '~/assets/styles/tokens.css',
    '~/assets/styles/base.scss'
  ],

  app: {
    head: {
      htmlAttrs: { lang: 'en' },
      script: [{ innerHTML: themeBootScript, tagPosition: 'head' }]
    }
  },

  i18n: {
    defaultLocale: 'en',
    // English is the default without a prefix (/login). More languages come later as a prefix (e.g. /de/login),
    // the English addresses then stay unchanged.
    strategy: 'prefix_except_default',
    // No language cookie: the language is in the address (privacy: no additional cookie).
    detectBrowserLanguage: false,
    locales: [{ code: 'en', language: 'en', name: 'English', file: 'en.json' }]
  },

  runtimeConfig: {
    public: {
      // Public address of the site (for absolute links in previews). Override: NUXT_PUBLIC_SITE_ORIGIN.
      siteOrigin: 'http://localhost:8080'
    },
    // Server side only: address of the API for SSR calls (override: NUXT_API_INTERNAL_BASE).
    apiInternalBase: 'http://localhost:8081'
  },

  // Public pages via SSR, protected areas as an SPA.
  routeRules: {
    '/studio': { ssr: false },
    '/studio/**': { ssr: false },
    '/account': { ssr: false },
    '/account/**': { ssr: false }
  },

  nitro: {
    // Development only: forward /api to the local API (in production the proxy does that).
    devProxy: {
      '/api': { target: 'http://localhost:8081/api', changeOrigin: true }
    }
  }
})
