// Applied to all responses (Nitro routeRules and server.ts).
// Content-Security-Policy is omitted here so Nitro routeRules on "/**" do not overwrite
// the per-request nonce CSP header generated for SSR HTML pages.
export const BASE_SECURITY_HEADERS = {
  "X-Frame-Options": "DENY",
  "X-Content-Type-Options": "nosniff",
  "Referrer-Policy": "strict-origin-when-cross-origin",
  "Permissions-Policy": "geolocation=(), camera=(), microphone=()",
  "Strict-Transport-Security": "max-age=2592000",
};

export const SECURITY_HEADERS = {
  ...BASE_SECURITY_HEADERS,
  "Content-Security-Policy": "frame-ancestors 'none'",
};
