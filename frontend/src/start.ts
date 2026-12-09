import { createStart, createCsrfMiddleware, createMiddleware } from "@tanstack/react-start";

import { buildContentSecurityPolicy, generateCspNonce } from "./lib/csp";
import { renderErrorPage } from "./lib/error-page";

const cspMiddleware = createMiddleware().server(async ({ next }) => {
  const cspNonce = generateCspNonce();
  const result = await next({ context: { cspNonce } });
  const contentType = result.response.headers.get("content-type") ?? "";
  if (contentType.includes("text/html")) {
    const csp = buildContentSecurityPolicy(cspNonce, import.meta.env.DEV);
    try {
      result.response.headers.set("Content-Security-Policy", csp);
    } catch {
      const headers = new Headers(result.response.headers);
      headers.set("Content-Security-Policy", csp);
      return {
        ...result,
        response: new Response(result.response.body, {
          status: result.response.status,
          statusText: result.response.statusText,
          headers,
        }),
      };
    }
  }
  return result;
});

const errorMiddleware = createMiddleware().server(async ({ next, context }) => {
  try {
    return await next();
  } catch (error) {
    if (error != null && typeof error === "object" && "statusCode" in error) {
      throw error;
    }
    console.error(error);
    const cspNonce = (context as { cspNonce?: string } | undefined)?.cspNonce;
    return new Response(renderErrorPage(cspNonce), {
      status: 500,
      headers: { "content-type": "text/html; charset=utf-8" },
    });
  }
});

const csrfMiddleware = createCsrfMiddleware({
  filter: (ctx) => ctx.handlerType === "serverFn",
});

export const startInstance = createStart(() => ({
  requestMiddleware: [cspMiddleware, errorMiddleware, csrfMiddleware],
}));
