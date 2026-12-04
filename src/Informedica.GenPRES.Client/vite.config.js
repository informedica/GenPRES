import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'
import Inspect from "vite-plugin-inspect"

const proxyPort = process.env.SERVER_PROXY_PORT || "8085";
const proxyTarget = "http://localhost:" + proxyPort;
console.log("proxying to", proxyTarget);

// GENPRES_LOG and GENPRES_PROD from the environment or the repository .env; a debug build of the
// client turns its Elmish trace and debugger on only when the server logs too, and never against
// production data
const repoEnv = loadEnv("", "../..", "GENPRES_");
const genpresLog = process.env.GENPRES_LOG ?? repoEnv.GENPRES_LOG ?? "";
const genpresProd = process.env.GENPRES_PROD ?? repoEnv.GENPRES_PROD ?? "";

// https://vite.dev/config/
export default defineConfig({
  base : "./",
  define: {
    __GENPRES_LOG__: JSON.stringify(genpresLog),
    __GENPRES_PROD__: JSON.stringify(genpresProd)
  },
  build: {
    outDir: "../../deploy/public",
    chunkSizeWarningLimit: 1000,
    // every asset is served as a file of its own: the content security policy refuses a font as a data: URL
    assetsInlineLimit: 0
  },
  server: {
    // outside production the browser opens on the stub launch page, which starts a session
    open: genpresProd === "1" ? false : "/stub/launch",
    proxy: {
        // redirect requests that start with /api/ to the server on port 8085
        "/api": {
            target: proxyTarget,
            changeOrigin: true,
        },
        // the stub LaunchScript page (plan 605): served by the server in full scope only
        "/stub": {
            target: proxyTarget,
            changeOrigin: true,
        },
        // the identity hop (uc-01 step 4): the stub IdentityProvider and the callback
        "/authorize": {
            target: proxyTarget,
            changeOrigin: true,
        },
        "/callback": {
            target: proxyTarget,
            changeOrigin: true,
        }
    }
  },
  plugins: [
    Inspect(),
    react({ include: /\.(fs|js|jsx|ts|tsx)$/, jsxRuntime: "automatic" })
  ],
})

