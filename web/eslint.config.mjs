// @ts-check
import eslint from '@eslint/js';
import angular from 'angular-eslint';
import tseslint from 'typescript-eslint';

/**
 * The workspace's libraries stand below the two apps: `ui` imports nothing of ours; `replay` and `charts` may import `ui` and
 * nothing else of ours, and reach no router and no HTTP client, since they are given everything as inputs. An import that breaks
 * this fails the lint. `authoring`, the course constructor, may also reach the router and its own API, since it is a set of pages;
 * it imports `ui` and nothing else of ours. And the school knows the constructor in one file only, the one that mounts it.
 */
const OUTSIDE_A_LIBRARY = {
  group: ['**/school', '**/school/**', '**/site', '**/site/**', '../../../**'],
  message: 'A library of the workspace imports nothing of the school or the site, and nothing by a path that leaves its own folder: it is given what it needs as inputs.',
};
const library = (name, others, paths = []) => ({
  files: [`projects/${name}/**/*.ts`],
  rules: {
    'no-restricted-imports': ['error', {
      patterns: [OUTSIDE_A_LIBRARY],
      paths: [
        ...others.map((other) => ({ name: other, message: `The ${name} library does not depend on ${other}.` })),
        ...paths.map((path) => ({ name: path, message: `The ${name} library is fed by inputs: no router, no HTTP client.` })),
      ],
    }],
  },
});
const NO_HOST = ['@angular/router', '@angular/common/http'];

export default tseslint.config(
  { ignores: ['dist/', '.angular/', 'projects/school/src/app/api/generated/'] },
  {
    files: ['**/*.ts'],
    extends: [eslint.configs.recommended, ...tseslint.configs.recommended, ...tseslint.configs.stylistic, ...angular.configs.tsRecommended],
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/component-selector': ['error', { type: 'element', prefix: 'app', style: 'kebab-case' }],
      '@angular-eslint/directive-selector': ['error', { type: 'attribute', prefix: 'app', style: 'camelCase' }],
      '@typescript-eslint/no-unused-vars': ['error', { argsIgnorePattern: '^_' }],
    },
  },
  library('ui', ['replay', 'charts', 'authoring']),
  library('replay', ['charts', 'authoring'], NO_HOST),
  library('charts', ['replay', 'authoring'], NO_HOST),
  library('authoring', ['replay', 'charts']),
  {
    files: ['projects/school/**/*.ts', 'projects/site/**/*.ts'],
    ignores: ['projects/school/src/app/authoring.ts'],
    rules: {
      'no-restricted-imports': ['error', {
        paths: [{ name: 'authoring', message: 'Only authoring.ts mounts the constructor: no page of the school depends on it.' }],
      }],
    },
  },
  {
    files: ['**/*.html'],
    extends: [...angular.configs.templateRecommended, ...angular.configs.templateAccessibility],
  },
);
