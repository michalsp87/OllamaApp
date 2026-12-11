import { useEffect, useRef, useState } from "react";

interface LoginScreenProps {
  clientId: string;
  onLogin: (idToken: string) => void;
}

/** Full-screen "Sign in with Google" using Google Identity Services. */
export function LoginScreen({ clientId, onLogin }: LoginScreenProps) {
  const buttonRef = useRef<HTMLDivElement>(null);
  const [ready, setReady] = useState(() => !!window.google?.accounts?.id);
  const [timedOut, setTimedOut] = useState(false);

  // The GIS script loads async — wait for it.
  useEffect(() => {
    if (ready) return;
    const started = Date.now();
    const timer = window.setInterval(() => {
      if (window.google?.accounts?.id) {
        setReady(true);
        window.clearInterval(timer);
      } else if (Date.now() - started > 10_000) {
        setTimedOut(true);
        window.clearInterval(timer);
      }
    }, 100);
    return () => window.clearInterval(timer);
  }, [ready]);

  useEffect(() => {
    const gis = window.google?.accounts.id;
    if (!ready || !gis || !buttonRef.current) return;

    gis.initialize({
      client_id: clientId,
      callback: (response) => onLogin(response.credential),
      auto_select: true,
    });
    gis.renderButton(buttonRef.current, {
      theme: window.matchMedia("(prefers-color-scheme: dark)").matches ? "filled_black" : "outline",
      size: "large",
      text: "signin_with",
      shape: "pill",
      locale: "pl",
    });
  }, [ready, clientId, onLogin]);

  return (
    <main className="login">
      <div className="login-card">
        <h2>Ollama Chat</h2>
        <p className="muted">Zaloguj się kontem Google, żeby korzystać z czatu.</p>
        <div ref={buttonRef} className="login-button" />
        {!ready && !timedOut && <p className="muted">Ładowanie logowania Google…</p>}
        {timedOut && (
          <p className="error-text">
            Nie udało się załadować skryptu Google (accounts.google.com). Sprawdź połączenie lub blokery reklam.
          </p>
        )}
      </div>
    </main>
  );
}
