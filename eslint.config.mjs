import js from "@eslint/js";
import globals from "globals";

export default [
    { ignores: ["content/wwwroot/vendor/**", "rot14-src/**", "node_modules/**"] },
    js.configs.recommended,
    {
        files: ["content/wwwroot/**/*.js"],
        languageOptions: { sourceType: "script", globals: globals.browser },
    },
    {
        files: ["tests/k6/**/*.js"],
        languageOptions: {
            globals: {
                ...globals.browser,
                __ENV: "readonly",
                __ITER: "readonly",
                __VU: "readonly",
                open: "readonly",
            },
        },
    },
];
