import { defineConfig } from "eslint/config"
import globals from "globals"
import js from "@eslint/js"
import tseslint from "typescript-eslint"
import pluginReact from "eslint-plugin-react"
import { readFileSync } from "node:fs"

// eslint-plugin-react's "detect" relies on context.getFilename(), removed in ESLint 10,
// so derive the major.minor from the installed React instead.
const reactVersion = JSON.parse(
    readFileSync(new URL("./node_modules/react/package.json", import.meta.url), "utf8"),
).version

export default defineConfig([
    { files: ["**/*.{js,mjs,cjs,ts,jsx,tsx}"] },
    {
        files: ["**/*.{js,mjs,cjs,ts,jsx,tsx}"],
        languageOptions: { globals: globals.browser },
    },
    {
        files: ["**/*.{js,mjs,cjs,ts,jsx,tsx}"],
        plugins: { js },
        extends: ["js/recommended"],
    },
    tseslint.configs.recommendedTypeChecked,
    {
        languageOptions: {
            parserOptions: {
                projectService: true,
                tsconfigRootDir: import.meta.dirname,
            },
        },
    },
    pluginReact.configs.flat.recommended,
    pluginReact.configs.flat["jsx-runtime"],
    {
        rules: {
            "@typescript-eslint/no-deprecated": "warn",
            "@typescript-eslint/only-throw-error": "off",
            "@typescript-eslint/no-unsafe-assignment": "off",
        },
    },
    {
        settings: {
            react: {
                version: reactVersion,
            },
        },
    },
])
