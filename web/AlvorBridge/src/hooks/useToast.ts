import { useCallback, useEffect, useRef, useState } from "react";

export interface ToastMessage {
  readonly message: string;
  readonly ok: boolean;
}

export interface ToastController {
  readonly toast: ToastMessage | null;
  readonly showToast: (message: string, ok: boolean) => void;
}

export function useToast(): ToastController {
  const [toast, setToast] = useState<ToastMessage | null>(null);
  const timerRef = useRef<number | null>(null);

  const showToast = useCallback((message: string, ok: boolean) => {
    setToast({ message, ok });
    if (timerRef.current !== null) window.clearTimeout(timerRef.current);
    timerRef.current = window.setTimeout(
      () => {
        setToast(null);
        timerRef.current = null;
      },
      ok ? 1800 : 4000,
    );
  }, []);

  useEffect(() => {
    return () => {
      if (timerRef.current !== null) window.clearTimeout(timerRef.current);
    };
  }, []);

  return { toast, showToast };
}
