"use client";

import { useEffect, useState } from "react";
import { usePathname, useRouter } from "next/navigation";
import { getAccessToken, logout } from "@/lib/auth";
import { useLocale } from "@/lib/i18n/LocaleContext";

const PUBLIC_PATHS = ["/login"];

// /dev/* routes render only outside production (they call notFound() there) and need no account.
function isPublicPath(pathname: string): boolean {
  return PUBLIC_PATHS.includes(pathname) || pathname.startsWith("/dev/");
}

export function AuthGuard({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const [ready, setReady] = useState(false);
  const { t } = useLocale();

  useEffect(() => {
    /* eslint-disable react-hooks/set-state-in-effect --
       localStorage (via getAccessToken) is a browser-only external system unavailable during
       SSR/hydration — this effect exists specifically to synchronize with it once mounted, which
       is the documented, legitimate use of an effect the lint rule otherwise guards against. */
    if (isPublicPath(pathname)) {
      setReady(true);
      return;
    }
    if (!getAccessToken()) {
      router.replace("/login");
      return;
    }
    setReady(true);
    /* eslint-enable react-hooks/set-state-in-effect */
  }, [pathname, router]);

  if (!ready) return null;

  const publicPath = isPublicPath(pathname);

  return (
    <>
      {!publicPath && (
        <div className="flex items-center justify-end bg-accent-blue/10 px-6 py-2 text-xs text-primary-blue">
          <button
            type="button"
            onClick={() => {
              void logout();
              router.replace("/login");
            }}
            className="underline"
          >
            {t("nav.logout")}
          </button>
        </div>
      )}
      {children}
    </>
  );
}
