// https://docs.expo.dev/guides/using-eslint/
const { defineConfig } = require('eslint/config');
const expoConfig = require('eslint-config-expo/flat');

module.exports = defineConfig([
  expoConfig,
  {
    // schema.d.ts is generated from the API's OpenAPI spec (npm run generate:api), never edited by hand.
    ignores: ['dist/*', 'src/api/schema.d.ts'],
  },
]);
