import { useCallback, useEffect, useRef, useState } from "react";

export interface DeleteArmHandle {
  readonly armedKey: string;
  readonly armOrConfirm: (key: string) => boolean;
  readonly disarm: () => void;
}

export function useDeleteArm(): DeleteArmHandle {
  const [armedKey, setArmedKey] = useState("");
  const timerRef = useRef<number | null>(null);

  const disarm = useCallback(() => {
    if (timerRef.current !== null) {
      window.clearTimeout(timerRef.current);
      timerRef.current = null;
    }
    setArmedKey("");
  }, []);

  useEffect(() => disarm, [disarm]);

  const armOrConfirm = useCallback(
    (key: string): boolean => {
      if (armedKey === key) {
        disarm();

        return true;
      }

      if (timerRef.current !== null) window.clearTimeout(timerRef.current);
      setArmedKey(key);
      timerRef.current = window.setTimeout(() => {
        setArmedKey("");
        timerRef.current = null;
      }, 3000);

      return false;
    },
    [armedKey, disarm],
  );

  return { armedKey, armOrConfirm, disarm };
}
