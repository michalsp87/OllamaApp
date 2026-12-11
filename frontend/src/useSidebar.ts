import { useCallback, useEffect, useState } from "react";

const MOBILE_QUERY = "(max-width: 768px)";
const STORAGE_KEY = "ollamaapp.sidebarOpen";

function readStored(): boolean {
  try {
    return localStorage.getItem(STORAGE_KEY) !== "0";
  } catch {
    return true;
  }
}

function store(open: boolean) {
  try {
    localStorage.setItem(STORAGE_KEY, open ? "1" : "0");
  } catch {
    // Storage unavailable — the state still lives in memory.
  }
}

/** Sidebar state: on desktop it is remembered between visits, on mobile it starts closed and works as a drawer. */
export function useSidebar() {
  const [isMobile, setIsMobile] = useState(() => window.matchMedia(MOBILE_QUERY).matches);
  const [open, setOpen] = useState(() => !window.matchMedia(MOBILE_QUERY).matches && readStored());

  useEffect(() => {
    const media = window.matchMedia(MOBILE_QUERY);
    const onChange = (e: MediaQueryListEvent) => {
      setIsMobile(e.matches);
      setOpen(e.matches ? false : readStored());
    };
    media.addEventListener("change", onChange);
    return () => media.removeEventListener("change", onChange);
  }, []);

  const toggle = useCallback(() => {
    setOpen((o) => {
      if (!isMobile) store(!o);
      return !o;
    });
  }, [isMobile]);

  const close = useCallback(() => setOpen(false), []);

  /** On mobile the drawer closes after picking something; on desktop it stays as it is. */
  const closeOnMobile = useCallback(() => {
    if (isMobile) setOpen(false);
  }, [isMobile]);

  return { open, isMobile, toggle, close, closeOnMobile };
}
