// https://nuxt.com/docs/api/configuration/nuxt-config

// Setzt data-theme am <html>, bevor etwas gerendert wird (kein Flackern).
// Gleiche Logik wie resolveTheme() in app/utils/theme.ts und preferenceAttributes() in app/utils/preferences.ts.
const themeBootScript = `(function(){var d=document.documentElement;try{var s=localStorage.getItem('athena-theme');var t=(s==='light'||s==='dark')?s:(window.matchMedia('(prefers-color-scheme: light)').matches?'light':'dark');d.setAttribute('data-theme',t);}catch(e){d.setAttribute('data-theme','dark');}try{var p=JSON.parse(localStorage.getItem('athena-prefs')||'{}');if(p.reduceMotion===true){d.setAttribute('data-motion','reduce');}if(p.textSize==='large'||p.textSize==='xlarge'){d.setAttribute('data-text-size',p.textSize);}if(p.highContrast===true){d.setAttribute('data-contrast','high');}}catch(e){}})();`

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
      htmlAttrs: { lang: 'en' },
      script: [{ innerHTML: themeBootScript, tagPosition: 'head' }]
    }
  },

  i18n: {
    defaultLocale: 'en',
    // Englisch ist Standard ohne Praefix (/login). Weitere Sprachen kommen spaeter als Praefix dazu (z. B. /de/login),
    // die englischen Adressen bleiben dann unveraendert.
    strategy: 'prefix_except_default',
    // Kein Sprach-Cookie: die Sprache steckt in der Adresse (Datenschutz: kein zusaetzliches Cookie).
    detectBrowserLanguage: false,
    locales: [{ code: 'en', language: 'en', name: 'English', file: 'en.json' }]
  },

  runtimeConfig: {
    public: {
      // Oeffentliche Adresse der Seite (fuer absolute Links in Vorschauen). Override: NUXT_PUBLIC_SITE_ORIGIN.
      siteOrigin: 'http://localhost:8080'
    },
    // Nur serverseitig: Adresse der API fuer SSR-Aufrufe (Override: NUXT_API_INTERNAL_BASE).
    apiInternalBase: 'http://localhost:8081'
  },

  // Oeffentliche Seiten per SSR, geschuetzte Bereiche als SPA.
  routeRules: {
    '/studio': { ssr: false },
    '/studio/**': { ssr: false },
    '/account': { ssr: false },
    '/account/**': { ssr: false }
  },

  nitro: {
    // Nur in der Entwicklung: /api an die lokale API weiterleiten (in Produktion macht das der Proxy).
    devProxy: {
      '/api': { target: 'http://localhost:8081/api', changeOrigin: true }
    }
  }
})
