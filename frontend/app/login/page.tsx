"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { login, register } from "@/lib/auth";
import { useLocale } from "@/lib/i18n/LocaleContext";

export default function LoginPage() {
  const router = useRouter();
  const { t } = useLocale();
  const [mode, setMode] = useState<"login" | "register">("login");
  const [displayName, setDisplayName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      if (mode === "login") {
        await login(email, password);
      } else {
        await register(displayName, email, password);
      }
      router.push("/dashboard");
    } catch {
      setError(mode === "login" ? t("login.errorLogin") : t("login.errorRegister"));
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div className="mx-auto max-w-sm space-y-6">
      <h1 className="text-xl font-semibold text-navy">{mode === "login" ? t("login.title") : t("login.registerTitle")}</h1>
      <form onSubmit={handleSubmit} className="space-y-4">
        {mode === "register" && (
          <label className="block text-sm">
            {t("login.displayName")}
            <input
              className="mt-1 w-full rounded border border-primary-blue/20 px-3 py-2"
              value={displayName}
              onChange={(event) => setDisplayName(event.target.value)}
              required
            />
          </label>
        )}
        <label className="block text-sm">
          {t("login.email")}
          <input
            type="email"
            className="mt-1 w-full rounded border border-primary-blue/20 px-3 py-2"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            required
          />
        </label>
        <label className="block text-sm">
          {t("login.password")}
          <input
            type="password"
            minLength={8}
            className="mt-1 w-full rounded border border-primary-blue/20 px-3 py-2"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            required
          />
        </label>
        {error && <p className="text-sm text-severity-high">{error}</p>}
        <button
          type="submit"
          disabled={submitting}
          className="w-full rounded bg-navy px-4 py-2 text-sm font-medium text-white disabled:opacity-50"
        >
          {mode === "login" ? t("login.submitLogin") : t("login.submitRegister")}
        </button>
      </form>
      <button
        type="button"
        className="text-sm text-primary-blue underline"
        onClick={() => setMode(mode === "login" ? "register" : "login")}
      >
        {mode === "login" ? t("login.switchToRegister") : t("login.switchToLogin")}
      </button>
    </div>
  );
}
