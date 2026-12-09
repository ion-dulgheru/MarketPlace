export function generateCspNonce(): string {
  const bytes = new Uint8Array(16);
  crypto.getRandomValues(bytes);
  let binary = "";
  for (const byte of bytes) {
    binary += String.fromCharCode(byte);
  }
  return btoa(binary);
}

export function buildContentSecurityPolicy(nonce: string, isDev = false): string {
  const rawApiUrl =
    (import.meta.env.VITE_API_URL as string | undefined) ||
    (typeof process !== "undefined" ? process.env["VITE_API_URL"] : undefined) ||
    "";
  const apiUrl = rawApiUrl.trim();
  const apiSource = apiUrl ? ` ${apiUrl}` : "";

  // Production uses strict per-request nonces with zero 'unsafe-inline' in script-src.
  // Vite's dev HMR client injects an un-nonced preamble script, so 'unsafe-inline' is dev-only.
  const scriptSrc = `script-src 'self' 'nonce-${nonce}' https://www.google.com/recaptcha/ https://www.gstatic.com/recaptcha/${isDev ? " 'unsafe-inline'" : ""}`;

  return [
    "default-src 'self'",
    scriptSrc,
    "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com",
    "font-src 'self' https://fonts.gstatic.com",
    `img-src 'self' data: blob: https://*.blob.core.windows.net${apiSource}`,
    `connect-src 'self'${apiSource} https://www.google.com/recaptcha/`,
    "frame-src https://www.google.com/recaptcha/",
    "frame-ancestors 'none'",
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
  ].join("; ");
}
