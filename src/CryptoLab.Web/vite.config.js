import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// SPA працює на порту 4200: саме цей origin вказано в клієнті lab-spa у Keycloak
export default defineConfig({
  plugins: [react()],
  server: { port: 4200, strictPort: true },
});
