// Minimal typings for Google Identity Services (loaded from https://accounts.google.com/gsi/client in index.html).

interface GoogleCredentialResponse {
  /** Google ID token (JWT) — sent to the backend as "Authorization: Bearer <credential>". */
  credential: string;
  select_by?: string;
}

interface GoogleIdConfiguration {
  client_id: string;
  callback: (response: GoogleCredentialResponse) => void;
  auto_select?: boolean;
  cancel_on_tap_outside?: boolean;
}

interface GoogleButtonConfiguration {
  type?: "standard" | "icon";
  theme?: "outline" | "filled_blue" | "filled_black";
  size?: "large" | "medium" | "small";
  text?: "signin_with" | "signup_with" | "continue_with" | "signin";
  shape?: "rectangular" | "pill" | "circle" | "square";
  locale?: string;
}

interface Window {
  google?: {
    accounts: {
      id: {
        initialize(config: GoogleIdConfiguration): void;
        renderButton(parent: HTMLElement, options: GoogleButtonConfiguration): void;
        prompt(): void;
        disableAutoSelect(): void;
      };
    };
  };
}
