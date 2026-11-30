/** @type {import('stylelint').Config} */
export default {
  extends: ['stylelint-config-standard-scss'],
  overrides: [
    { files: ['**/*.vue'], customSyntax: 'postcss-html' }
  ],
  ignoreFiles: ['.nuxt/**', '.output/**', 'node_modules/**'],
  rules: {
    // Farben ausschliesslich ueber Design-Tokens (siehe app/assets/styles/tokens.css).
    'color-no-hex': true,
    'color-named': 'never',
    'function-disallowed-list': ['rgb', 'rgba', 'hsl', 'hsla'],
    // BEM-artige Klassen (header__logo, badge--ok) erlauben.
    'selector-class-pattern': null,
    'scss/dollar-variable-pattern': null,
    'custom-property-pattern': null,
    'no-descending-specificity': null
  }
}
