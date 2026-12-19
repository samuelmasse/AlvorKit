import "./styles/tokens.css";
import "./styles/controls.css";
import "./styles/layout.css";
import "./styles/tags.css";
import "./styles/explorer.css";
import "./styles/canvas.css";
import "./styles/uiDebug.css";
import "./styles/inspector.css";
import "./styles/editor.css";
import "./styles/drawer.css";
import "./styles/panels.css";
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { App } from "./App";

const rootElement = document.getElementById("root");

if (rootElement) {
  createRoot(rootElement).render(
    <StrictMode>
      <App />
    </StrictMode>,
  );
}
