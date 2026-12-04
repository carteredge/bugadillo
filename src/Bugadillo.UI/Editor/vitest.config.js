import { defineConfig } from "vitest/config";

export default defineConfig({
    test: {
        environment: "jsdom",
        include: ["test/**/*.test.js"],
        setupFiles: ["test/setup.js"],
        coverage: {
            provider: "v8",
            include: ["src/**/*.js"],
            reporter: ["text", "html"],
            reportsDirectory: "coverage",
            thresholds: { lines: 85, branches: 85, functions: 85, statements: 85 },
        },
    },
});
