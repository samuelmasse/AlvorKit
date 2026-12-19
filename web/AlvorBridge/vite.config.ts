import fs from "node:fs";
import path from "node:path";
import react from "@vitejs/plugin-react";
import { defineConfig, type Plugin } from "vite";
import { viteSingleFile } from "vite-plugin-singlefile";

const OUT_DIR = path.resolve(__dirname, "../../src/AlvorKit.Bridge/Resources");
const TOKEN_MARKER = "<!--BRIDGE_TOKEN-->";

function bridgeSingleFilePostprocess(): Plugin {
  return {
    name: "alvor-bridge-singlefile-postprocess",
    enforce: "post",
    writeBundle() {
      const outputPath = path.join(OUT_DIR, "index.html");

      if (!fs.existsSync(outputPath)) return;

      let html = fs.readFileSync(outputPath, "utf8");

      if (!html.includes(TOKEN_MARKER)) {
        html = html.replace("<title>", `${TOKEN_MARKER}\n  <title>`);
      }

      const normalized =
        html
          .replace(/\r\n/g, "\n")
          .split("\n")
          .map((line) => line.replace(/[ \t]+$/g, ""))
          .join("\n")
          .replace(/\n*$/, "") + "\n";

      fs.writeFileSync(outputPath, normalized, "utf8");
    },
  };
}

export default defineConfig({
  plugins: [react(), viteSingleFile(), bridgeSingleFilePostprocess()],
  server: {
    port: 5173,
    proxy: {
      "/api": {
        target: "http://127.0.0.1:27750",
        changeOrigin: false,
      },
    },
  },
  build: {
    outDir: "../../src/AlvorKit.Bridge/Resources",
    emptyOutDir: false,
    cssCodeSplit: false,
    assetsInlineLimit: 100_000_000,
    sourcemap: false,
  },
});
