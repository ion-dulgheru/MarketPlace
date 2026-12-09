import { defineConfig } from "vite";
import { tanstackStart } from "@tanstack/react-start/plugin/vite";
import viteReact from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import tsconfigPaths from "vite-tsconfig-paths";
import { nitro } from "nitro/vite";
import { BASE_SECURITY_HEADERS, SECURITY_HEADERS } from "./src/lib/security-headers";

export default defineConfig(({ command }) => ({
  resolve: {
    dedupe: ["react", "react-dom"],
  },
  plugins: [
    tanstackStart({
      server: { entry: "server" },
    }),
    viteReact(),
    tailwindcss(),
    tsconfigPaths(),
    ...(command === "build"
      ? [
          nitro({
            preset: "node-server",
            routeRules: {
              "/**": { headers: BASE_SECURITY_HEADERS },
              "/assets/**": { headers: SECURITY_HEADERS },
            },
          }),
        ]
      : []),
  ],
}));
