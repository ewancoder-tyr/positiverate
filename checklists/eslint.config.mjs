// @ts-check
import eslint from '@eslint/js';
import angular from 'angular-eslint';
import tseslint from 'typescript-eslint';

/**
 * `src/checklist` is the part another site can take: the format, the marks, and the board that shows one checklist.
 * It is given its checklist as an input, so it knows no library, no router, and nothing of the app around it.
 */
const BOARD_STANDS_ALONE = {
  files: ['src/checklist/**/*.ts'],
  rules: {
    'no-restricted-imports': [
      'error',
      {
        patterns: [
          {
            group: ['**/app/**', '../app', '**/library/**'],
            message: 'The checklist module is given what it shows as inputs: nothing of the app or the library.',
          },
        ],
        paths: [
          {
            name: '@angular/router',
            message: 'The checklist module has no addresses of its own: its host does the routing.',
          },
        ],
      },
    ],
  },
};

export default tseslint.config(
  { ignores: ['dist/', '.angular/', 'dev/'] },
  {
    files: ['**/*.ts'],
    extends: [
      eslint.configs.recommended,
      ...tseslint.configs.recommended,
      ...tseslint.configs.stylistic,
      ...angular.configs.tsRecommended,
    ],
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/component-selector': ['error', { type: 'element', prefix: 'app', style: 'kebab-case' }],
      '@typescript-eslint/no-unused-vars': ['error', { argsIgnorePattern: '^_' }],
    },
  },
  BOARD_STANDS_ALONE,
  {
    files: ['**/*.html'],
    extends: [...angular.configs.templateRecommended, ...angular.configs.templateAccessibility],
  },
);
