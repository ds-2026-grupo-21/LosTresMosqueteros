const angular = require('angular-eslint');
const tseslint = require('typescript-eslint');

module.exports = [
  { ignores: ['dist/**', '.angular/**', 'projects/**'] },
  ...angular.configs.tsRecommended.map(config => ({ ...config, files: ['**/*.ts'] })),
  {
    files: ['**/*.ts'],
    languageOptions: { parser: tseslint.parser },
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/directive-selector': ['error', { type: 'attribute', prefix: 'app', style: 'camelCase' }],
      '@angular-eslint/component-selector': ['error', { type: 'element', prefix: 'app', style: 'kebab-case' }],
    },
  },
  ...angular.configs.templateRecommended.map(config => ({ ...config, files: ['**/*.html'] })),
];
