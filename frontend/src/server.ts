import "./lib/error-capture";

import { consumeLastCapturedError } from "./lib/error-capture";
import { buildContentSecurityPolicy, generateCspNonce } from "./lib/csp";
import { renderErrorPage } from "./lib/error-page";
import { SECURITY_HEADERS } from "./lib/security-headers";

type ServerEntry = {
  fetch: (request: Request, env: unknown, ctx: unknown) => Promise<Response> | Response;
};

let serverEntryPromise: Promise<ServerEntry> | undefined;

async function getServerEntry(): Promise<ServerEntry> {
  if (!serverEntryPromise) {
    serverEntryPromise = import("@tanstack/react-start/server-entry").then(
      (m) => (m.default ?? m) as ServerEntry,
    );
  }
  return serverEntryPromise;
}

async function normalizeCatastrophicSsrResponse(response: Response): Promise<Response> {
  if (response.status < 500) return response;
  const contentType = response.headers.get("content-type") ?? "";
  if (!contentType.includes("application/json")) return response;

  const body = await response.clone().text();
  if (!isH3SwallowedErrorBody(body)) return response;

  console.error(consumeLastCapturedError() ?? new Error(`h3 swallowed SSR error: ${body}`));
  const nonce = generateCspNonce();
  return new Response(renderErrorPage(nonce), {
    status: 500,
    headers: {
      "content-type": "text/html; charset=utf-8",
      "Content-Security-Policy": buildContentSecurityPolicy(nonce, import.meta.env.DEV),
    },
  });
}

function isH3SwallowedErrorBody(body: string): boolean {
  try {
    const payload = JSON.parse(body) as { unhandled?: unknown; message?: unknown };
    return payload.unhandled === true && payload.message === "HTTPError";
  } catch {
    return false;
  }
}

function withSecurityHeaders(response: Response): Response {
  const headers = new Headers(response.headers);
  for (const [name, value] of Object.entries(SECURITY_HEADERS)) {
    if (name.toLowerCase() === "content-security-policy" && headers.has(name)) {
      continue;
    }
    headers.set(name, value);
  }
  return new Response(response.body, {
    status: response.status,
    statusText: response.statusText,
    headers,
  });
}

export default {
  async fetch(request: Request, env: unknown, ctx: unknown) {
    try {
      const handler = await getServerEntry();
      const response = await handler.fetch(request, env, ctx);
      return withSecurityHeaders(await normalizeCatastrophicSsrResponse(response));
    } catch (error) {
      console.error(error);
      const nonce = generateCspNonce();
      return withSecurityHeaders(
        new Response(renderErrorPage(nonce), {
          status: 500,
          headers: {
            "content-type": "text/html; charset=utf-8",
            "Content-Security-Policy": buildContentSecurityPolicy(nonce, import.meta.env.DEV),
          },
        }),
      );
    }
  },
};
