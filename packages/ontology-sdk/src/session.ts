import { useCallback, useSyncExternalStore } from "react";
import { FilmOsClient } from "./production-client";

// Development session (ADR-0005): the chosen dev user id is kept in localStorage and sent as X-FilmOS-User.
const KEY = "filmos.devUserId";
const listeners = new Set<() => void>();

function read(): string | null {
  return typeof localStorage === "undefined" ? null : localStorage.getItem(KEY);
}

export const client = new FilmOsClient({ getUserId: read });

export function useDevSession() {
  const userId = useSyncExternalStore(
    (cb) => {
      listeners.add(cb);
      window.addEventListener("storage", cb);
      return () => {
        listeners.delete(cb);
        window.removeEventListener("storage", cb);
      };
    },
    read,
    () => null,
  );
  const setUserId = useCallback((id: string | null) => {
    if (id) localStorage.setItem(KEY, id);
    else localStorage.removeItem(KEY);
    listeners.forEach((l) => l());
  }, []);
  return { userId, setUserId };
}
