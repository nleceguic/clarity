import Link from "next/link";

const LINKS = [
  { href: "/dashboard", label: "Dashboard" },
  { href: "/champions", label: "Champions" },
  { href: "/training", label: "Training" },
];

export function NavBar() {
  return (
    <nav className="bg-navy text-white">
      <div className="mx-auto flex max-w-5xl items-center gap-6 px-6 py-4">
        <span className="font-semibold tracking-tight">Clarity</span>
        {LINKS.map((link) => (
          <Link key={link.href} href={link.href} className="text-sm text-white/80 hover:text-white">
            {link.label}
          </Link>
        ))}
      </div>
    </nav>
  );
}
