import { useState, type FormEvent } from "react";
import { QRCodeSVG } from "qrcode.react";
import { Check, Copy, Download, KeyRound, ShieldAlert, ShieldCheck } from "lucide-react";
import { Button } from "@/components/ui/button";
import { MfaCodeInput } from "@/components/Account/MfaCodeInput";
import { disableMfa, enableMfa, regenerateRecoveryCodes, setupMfa, type MfaSetup } from "@/api/mfa";
import { forceRefreshAccessToken } from "@/lib/api-client";

export function TwoFactorSection({
  enabled,
  isAdmin = false,
  recoveryCodesRemaining = 0,
  onChanged,
  onRecoveryCodesChanged,
}: {
  enabled: boolean;
  isAdmin?: boolean;
  recoveryCodesRemaining?: number;
  onChanged: (enabled: boolean, recoveryCodesCount?: number) => void;
  onRecoveryCodesChanged?: (remaining: number) => void;
}) {
  const [setup, setSetup] = useState<MfaSetup | null>(null);
  const [starting, setStarting] = useState(false);
  const [password, setPassword] = useState("");
  const [disabling, setDisabling] = useState(false);
  const [regenerating, setRegenerating] = useState(false);
  const [recoveryCodes, setRecoveryCodes] = useState<string[] | null>(null);
  const [copied, setCopied] = useState(false);
  const [code, setCode] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const run = async (action: () => Promise<void>) => {
    setError(null);
    setSuccess(null);
    setLoading(true);
    try {
      await action();
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : "Something went wrong");
    } finally {
      setCode("");
      setPassword("");
      setLoading(false);
    }
  };

  const reset = () => {
    setSetup(null);
    setStarting(false);
    setDisabling(false);
    setRegenerating(false);
    setCode("");
    setPassword("");
    setError(null);
  };

  const handleStart = (event: FormEvent) => {
    event.preventDefault();
    void run(async () => {
      setSetup(await setupMfa(password));
      setStarting(false);
    });
  };

  const handleEnable = (event: FormEvent) => {
    event.preventDefault();
    void run(async () => {
      const codes = await enableMfa(code);
      await forceRefreshAccessToken();
      setSetup(null);
      setRecoveryCodes(codes);
      setCopied(false);
      setSuccess("Two-step verification is now on. Save your recovery codes below.");
      onChanged(true, codes.length);
    });
  };

  const handleRegenerate = (event: FormEvent) => {
    event.preventDefault();
    void run(async () => {
      const codes = await regenerateRecoveryCodes(password);
      setRegenerating(false);
      setRecoveryCodes(codes);
      setCopied(false);
      setSuccess("Generated 10 new recovery codes. Previous unused codes are now invalid.");
      onRecoveryCodesChanged?.(codes.length);
    });
  };

  const handleDisable = (event: FormEvent) => {
    event.preventDefault();
    void run(async () => {
      await disableMfa(code);
      await forceRefreshAccessToken();
      setDisabling(false);
      setRecoveryCodes(null);
      setSuccess("Two-step verification is now off.");
      onChanged(false, 0);
    });
  };

  const handleCopyCodes = async () => {
    if (!recoveryCodes) return;
    await navigator.clipboard.writeText(recoveryCodes.join("\n"));
    setCopied(true);
  };

  const handleDownloadCodes = () => {
    if (!recoveryCodes) return;
    const content = [
      "OpenKey MFA Recovery Codes",
      "Each code can only be used once.",
      "",
      ...recoveryCodes,
      "",
    ].join("\n");
    const blob = new Blob([content], { type: "text/plain;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = "openkey-recovery-codes.txt";
    link.click();
    URL.revokeObjectURL(url);
  };

  return (
    <section className="mt-8 rounded-lg border border-border bg-card p-6 sm:p-10">
      <div className="flex items-center gap-2">
        <ShieldCheck className="size-5 text-primary" />
        <h2 className="font-display text-2xl">Two-step verification</h2>
      </div>
      <p className="mt-2 text-sm text-muted-foreground">
        {enabled
          ? "On. Logging in requires a code from your authenticator app or a recovery code."
          : "Off. Protect your account with a code from an authenticator app, in addition to your password."}
      </p>

      {isAdmin && !enabled && (
        <div
          role="alert"
          className="mt-4 flex items-start gap-3 rounded-md border border-amber-500/40 bg-amber-500/10 p-4 text-sm text-amber-900 dark:text-amber-200"
        >
          <ShieldAlert className="mt-0.5 size-5 shrink-0" />
          <p>
            Administrator accounts must have two-step verification enabled before accessing admin
            tools.
          </p>
        </div>
      )}

      {!enabled && !setup && !starting && (
        <Button
          className="mt-6"
          onClick={() => {
            setSuccess(null);
            setStarting(true);
          }}
        >
          Turn on
        </Button>
      )}

      {!enabled && !setup && starting && (
        <form className="mt-6 grid max-w-md gap-4" onSubmit={handleStart}>
          <label className="grid gap-2 text-sm font-medium">
            Enter your current password to continue
            <input
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              className="h-11 rounded-md border border-input bg-background px-3 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
            />
          </label>
          <div className="flex flex-wrap gap-2">
            <Button type="submit" disabled={loading || password.length === 0}>
              {loading ? "Preparing…" : "Continue"}
            </Button>
            <Button type="button" variant="outline" disabled={loading} onClick={reset}>
              Cancel
            </Button>
          </div>
        </form>
      )}

      {!enabled && setup && (
        <form className="mt-6 grid max-w-md gap-4" onSubmit={handleEnable}>
          <p className="text-sm">
            1. Scan this QR code with Google Authenticator, Microsoft Authenticator or a similar
            app.
          </p>
          <div className="w-fit rounded-md bg-white p-4">
            <QRCodeSVG value={setup.otpAuthUri} size={192} title="Authenticator setup QR code" />
          </div>
          <p className="text-sm text-muted-foreground">
            Can&apos;t scan it? Enter this key manually:
            <code className="mt-1 block break-all font-mono text-foreground">{setup.secret}</code>
          </p>
          <MfaCodeInput
            label="2. Enter the 6-digit code from the app"
            value={code}
            onChange={setCode}
          />
          <div className="flex flex-wrap gap-2">
            <Button type="submit" disabled={loading || code.length !== 6}>
              {loading ? "Checking…" : "Confirm"}
            </Button>
            <Button type="button" variant="outline" disabled={loading} onClick={reset}>
              Cancel
            </Button>
          </div>
        </form>
      )}

      {enabled && recoveryCodes && (
        <div className="mt-6 max-w-lg rounded-lg border border-primary/30 bg-primary/5 p-5">
          <div className="flex items-center gap-2 font-medium text-foreground">
            <KeyRound className="size-4 text-primary" />
            Save your recovery codes
          </div>
          <p className="mt-1 text-sm text-muted-foreground">
            Store these codes somewhere safe. Each code works once if you lose access to your
            authenticator app, and they will not be shown again.
          </p>
          <div className="mt-4 grid grid-cols-2 gap-2 rounded-md border border-border bg-background p-4 font-mono text-sm">
            {recoveryCodes.map((rc) => (
              <div key={rc} className="select-all">
                {rc}
              </div>
            ))}
          </div>
          <div className="mt-4 flex flex-wrap gap-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => void handleCopyCodes()}
            >
              {copied ? <Check className="mr-1.5 size-4" /> : <Copy className="mr-1.5 size-4" />}
              {copied ? "Copied" : "Copy all"}
            </Button>
            <Button type="button" variant="outline" size="sm" onClick={handleDownloadCodes}>
              <Download className="mr-1.5 size-4" />
              Download .txt
            </Button>
            <Button
              type="button"
              size="sm"
              onClick={() => {
                setRecoveryCodes(null);
                setCopied(false);
              }}
            >
              Done, I saved them
            </Button>
          </div>
        </div>
      )}

      {enabled && !disabling && !regenerating && (
        <div className="mt-6 space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-md border border-border bg-background/60 px-4 py-3 text-sm">
            <div>
              <span className="font-medium">Recovery codes:</span>{" "}
              <span className="text-muted-foreground">
                {recoveryCodesRemaining} unused code{recoveryCodesRemaining === 1 ? "" : "s"}{" "}
                remaining
              </span>
            </div>
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => {
                setSuccess(null);
                setError(null);
                setRegenerating(true);
              }}
            >
              Regenerate recovery codes
            </Button>
          </div>

          {isAdmin ? (
            <p className="text-xs text-muted-foreground">
              Two-step verification is mandatory for administrator accounts and cannot be turned
              off.
            </p>
          ) : (
            <Button
              variant="outline"
              className="text-destructive hover:text-destructive"
              onClick={() => {
                setSuccess(null);
                setDisabling(true);
              }}
            >
              Turn off
            </Button>
          )}
        </div>
      )}

      {enabled && regenerating && (
        <form className="mt-6 grid max-w-md gap-4" onSubmit={handleRegenerate}>
          <p className="text-sm text-muted-foreground">
            Generating new codes replaces any unused recovery codes you already have.
          </p>
          <label className="grid gap-2 text-sm font-medium">
            Enter your current password to continue
            <input
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              className="h-11 rounded-md border border-input bg-background px-3 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
            />
          </label>
          <div className="flex flex-wrap gap-2">
            <Button type="submit" disabled={loading || password.length === 0}>
              {loading ? "Generating…" : "Generate new codes"}
            </Button>
            <Button type="button" variant="outline" disabled={loading} onClick={reset}>
              Cancel
            </Button>
          </div>
        </form>
      )}

      {enabled && disabling && !isAdmin && (
        <form className="mt-6 grid max-w-md gap-4" onSubmit={handleDisable}>
          <MfaCodeInput
            label="Enter a code from your authenticator app to turn this off"
            value={code}
            onChange={setCode}
          />
          <div className="flex flex-wrap gap-2">
            <Button type="submit" variant="destructive" disabled={loading || code.length !== 6}>
              {loading ? "Checking…" : "Turn off"}
            </Button>
            <Button type="button" variant="outline" disabled={loading} onClick={reset}>
              Cancel
            </Button>
          </div>
        </form>
      )}

      {error && (
        <p
          role="alert"
          className="mt-4 max-w-md rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive"
        >
          {error}
        </p>
      )}
      {success && (
        <p
          role="status"
          className="mt-4 max-w-md rounded-md bg-primary/10 px-3 py-2 text-sm text-primary"
        >
          {success}
        </p>
      )}
    </section>
  );
}
