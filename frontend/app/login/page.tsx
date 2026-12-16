"use client";

import { useId, useRef, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { AuthError, login, register, safeReturnPath } from "@/lib/auth";
import { useLocale } from "@/lib/i18n/LocaleContext";
import type { TranslationKey } from "@/lib/i18n/translations";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FOCUS_RING } from "@/components/ui/focus";
import { LocaleToggle } from "@/components/layout/LocaleToggle";

type Mode = "login" | "register";
type Field = "displayName" | "email" | "password";
type Values = Record<Field, string>;
type FieldErrors = Partial<Record<Field, TranslationKey>>;

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const FIELD_ORDER: Field[] = ["displayName", "email", "password"];

// Mirrors the API's RegisterRequest/LoginRequest annotations (Clarity.Contracts/Auth/AuthRequests.cs).
function validate(mode: Mode, values: Values): FieldErrors {
  const errors: FieldErrors = {};
  if (mode === "register") {
    const name = values.displayName.trim();
    if (!name) errors.displayName = "login.validation.displayNameRequired";
    else if (name.length > 64) errors.displayName = "login.validation.displayNameTooLong";
  }
  const email = values.email.trim();
  if (!email) errors.email = "login.validation.emailRequired";
  else if (!EMAIL_PATTERN.test(email)) errors.email = "login.validation.emailInvalid";
  if (!values.password) errors.password = "login.validation.passwordRequired";
  else if (mode === "register" && values.password.length < 8) errors.password = "login.validation.passwordTooShort";
  else if (mode === "register" && values.password.length > 128) errors.password = "login.validation.passwordTooLong";
  return errors;
}

const SUBMIT_ERRORS: Record<AuthError["kind"], TranslationKey> = {
  invalidCredentials: "login.errorInvalidCredentials",
  emailTaken: "login.errorEmailTaken",
  invalidInput: "login.errorInvalidInput",
  rateLimited: "login.errorRateLimited",
  unavailable: "login.errorUnavailable",
};

export default function LoginPage() {
  const router = useRouter();
  const { t } = useLocale();
  const ids = useId();
  const formErrorRef = useRef<HTMLParagraphElement>(null);
  const [mode, setMode] = useState<Mode>("login");
  const [values, setValues] = useState<Values>({ displayName: "", email: "", password: "" });
  const [touched, setTouched] = useState<Partial<Record<Field, boolean>>>({});
  const [submitError, setSubmitError] = useState<TranslationKey | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const errors = validate(mode, values);
  const visibleError = (field: Field) => (touched[field] ? errors[field] : undefined);

  function update(field: Field, value: string) {
    setValues((current) => ({ ...current, [field]: value }));
  }

  function switchMode() {
    setMode(mode === "login" ? "register" : "login");
    setTouched({});
    setSubmitError(null);
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setSubmitError(null);
    setTouched({ displayName: true, email: true, password: true });

    const firstInvalid = FIELD_ORDER.find((field) => errors[field]);
    if (firstInvalid) {
      document.getElementById(`${ids}-${firstInvalid}`)?.focus();
      return;
    }

    setSubmitting(true);
    try {
      if (mode === "login") {
        await login(values.email.trim(), values.password);
      } else {
        await register(values.displayName.trim(), values.email.trim(), values.password);
      }
      router.replace(safeReturnPath(new URLSearchParams(window.location.search).get("next")));
    } catch (error) {
      const kind = error instanceof AuthError ? error.kind : "unavailable";
      // A 401 from register cannot happen; anything unexpected reads as the server being unavailable.
      setSubmitError(SUBMIT_ERRORS[kind]);
      setSubmitting(false);
      requestAnimationFrame(() => formErrorRef.current?.focus());
    }
  }

  function renderField(field: Field, label: string, input: { type: string; autoComplete: string }, hint?: string) {
    const id = `${ids}-${field}`;
    const error = visibleError(field);
    const describedBy = [error ? `${id}-error` : null, hint ? `${id}-hint` : null].filter(Boolean).join(" ") || undefined;
    return (
      <div className="flex flex-col gap-1.5">
        <label htmlFor={id} className="text-sm font-medium text-fg">
          {label}
        </label>
        <input
          id={id}
          name={field}
          type={input.type}
          autoComplete={input.autoComplete}
          value={values[field]}
          onChange={(event) => update(field, event.target.value)}
          onBlur={() => setTouched((current) => ({ ...current, [field]: true }))}
          aria-invalid={error ? true : undefined}
          aria-describedby={describedBy}
          className={`h-10 rounded-md border bg-canvas px-3 text-sm text-fg placeholder:text-fg-muted ${FOCUS_RING} ${
            error ? "border-danger" : "border-line-strong"
          }`}
        />
        {hint && !error && (
          <p id={`${id}-hint`} className="text-xs text-fg-muted">
            {hint}
          </p>
        )}
        {error && (
          <p id={`${id}-error`} className="text-xs text-danger">
            {t(error)}
          </p>
        )}
      </div>
    );
  }

  return (
    <main className="flex min-h-screen flex-col items-center justify-center px-4 py-10">
      <div className="w-full max-w-sm space-y-6">
        <div className="space-y-2 text-center">
          <p className="text-2xl font-semibold tracking-tight text-fg">Clarity</p>
          <p className="text-sm text-fg-secondary">{t("login.tagline")}</p>
        </div>

        <Card className="space-y-5 p-6">
          <h1 className="text-lg font-semibold text-fg">{mode === "login" ? t("login.title") : t("login.registerTitle")}</h1>

          {submitError && (
            <p ref={formErrorRef} role="alert" tabIndex={-1} className="rounded-md border border-danger/40 bg-danger/5 px-3 py-2 text-sm text-danger outline-none">
              {t(submitError)}
            </p>
          )}

          <form onSubmit={handleSubmit} noValidate className="space-y-4">
            {mode === "register" && renderField("displayName", t("login.displayName"), { type: "text", autoComplete: "nickname" })}
            {renderField("email", t("login.email"), { type: "email", autoComplete: "email" })}
            {renderField(
              "password",
              t("login.password"),
              { type: "password", autoComplete: mode === "login" ? "current-password" : "new-password" },
              mode === "register" ? t("login.passwordHint") : undefined,
            )}
            <Button type="submit" disabled={submitting} className="h-10 w-full">
              {submitting ? t("login.submitting") : mode === "login" ? t("login.submitLogin") : t("login.submitRegister")}
            </Button>
          </form>

          <button type="button" onClick={switchMode} className={`w-full rounded-md text-sm text-accent-fg underline-offset-2 hover:underline ${FOCUS_RING}`}>
            {mode === "login" ? t("login.switchToRegister") : t("login.switchToLogin")}
          </button>
        </Card>

        <div className="flex justify-center">
          <LocaleToggle />
        </div>
      </div>
    </main>
  );
}
