import { defineConfig } from "vitest/config";

export default defineConfig({
    test: {
        environment: "jsdom",
        include: ["test/**/*.test.js"],
        setupFiles: ["test/setup.js"],
        coverage: {
            provider: "v8",
            allowExternal: true,
            include: ["src/**/*.js", "../wwwroot/menus.js", "../wwwroot/focus.js", "../wwwroot/layout.js", "../wwwroot/shortcuts.js", "../wwwroot/bugadillo.js", "../wwwroot/preview.js", "../wwwroot/tabs.js", "../wwwroot/explorer.js"],
            reporter: ["text", "html"],
            reportsDirectory: "coverage",
            thresholds: { lines: 85, branches: 85, functions: 85, statements: 85 },
        },
    },
});
