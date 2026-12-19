import { useEffect, useRef } from "react";

export function useAutoPoll(
  enabled: boolean,
  intervalMs: number,
  callback: () => void,
  refreshOnVisible = false,
): void {
  const cbRef = useRef(callback);
  cbRef.current = callback;

  useEffect(() => {
    if (!enabled || intervalMs <= 0) return;

    const timer = window.setInterval(() => {
      if (!document.hidden) cbRef.current();
    }, intervalMs);

    return () => window.clearInterval(timer);
  }, [enabled, intervalMs]);

  useEffect(() => {
    if (!enabled || intervalMs <= 0 || !refreshOnVisible) return;

    const onVisibility = () => {
      if (!document.hidden) cbRef.current();
    };

    document.addEventListener("visibilitychange", onVisibility);

    return () => document.removeEventListener("visibilitychange", onVisibility);
  }, [enabled, intervalMs, refreshOnVisible]);
}
