'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import type { ReactNode } from 'react';

type ShellUser = { fullName: string; role: string; photoUrl?: string | null };

const API_ORIGIN = (process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api').replace(/\/api\/?$/, '');

function avatarSrc(url?: string | null) {
  if (!url) return null;
  return url.startsWith('http') ? url : `${API_ORIGIN}${url}`;
}

const NAV_ITEMS: Record<string, { href: string; label: string; icon: string }[]> = {
  PASSENGER: [
    { href: '/', label: 'ዋና ገጽ', icon: '🏠' },
    { href: '/complaints', label: 'አቤቱታዎቼ', icon: '📋' }
  ],
  SUPERVISOR: [
    { href: '/complaints/cases', label: 'የቅሬታ ጉዳዮች', icon: '📋' },
    { href: '/supervisor', label: 'ወረፋ አስተዳደር', icon: '🛂' },
    { href: '/supervisor/reports', label: 'ሪፖርቶች', icon: '📊' },
    { href: '/', label: 'ዋና ገጽ', icon: '🏠' }
  ],
  DRIVER: [
    { href: '/complaints/cases', label: 'የቅሬታ ጉዳዮች', icon: '📋' },
    { href: '/', label: 'ዋና ገጽ', icon: '🏠' }
  ],
  COMPLAINTS_OFFICER: [
    { href: '/complaints/cases', label: 'የቅሬታ ጉዳዮች', icon: '📋' },
    { href: '/', label: 'ዋና ገጽ', icon: '🏠' }
  ],
  COMPLAINTS_MANAGER: [
    { href: '/complaints/cases', label: 'የቅሬታ ጉዳዮች', icon: '📋' },
    { href: '/', label: 'ዋና ገጽ', icon: '🏠' }
  ],
  ORG_HEAD: [
    { href: '/complaints/cases', label: 'የቅሬታ ጉዳዮች', icon: '📋' },
    { href: '/', label: 'ዋና ገጽ', icon: '🏠' }
  ],
  ADMIN: [
    { href: '/complaints/cases', label: 'የቅሬታ ጉዳዮች', icon: '📋' },
    { href: '/admin', label: 'ዳሽቦርድ', icon: '📊' },
    { href: '/admin/buses', label: 'አውቶቡሶች', icon: '🚌' },
    { href: '/admin/users', label: 'ተጠቃሚዎች', icon: '👥' },
    { href: '/supervisor', label: 'ወረፋ አስተዳደር', icon: '🛂' },
    { href: '/supervisor/reports', label: 'ሪፖርቶች', icon: '📈' },
    { href: '/', label: 'ዋና ገጽ', icon: '🏠' }
  ]
};

export default function AppShell({ user, onLogout, children }: { user: ShellUser; onLogout: () => void; children: ReactNode }) {
  const pathname = usePathname();
  const links = NAV_ITEMS[user.role] ?? NAV_ITEMS.PASSENGER;
  const isActive = (href: string) => (href === '/' ? pathname === '/' : pathname.startsWith(href));

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <Link href="/" className="sidebar-brand">
          <img src="/pb.jpg" alt="ወረፋ ሎጎ" />
          <span>የአውቶቡስ<br />ወረፋ ስርዓት</span>
        </Link>
        <nav className="side-nav">
          {links.map(l => (
            <Link key={l.href + l.label} href={l.href} className={isActive(l.href) ? 'active' : ''}>
              <span className="nav-icon">{l.icon}</span> {l.label}
            </Link>
          ))}
        </nav>
        <div className="side-user">
          <div className="side-user-head">
            {avatarSrc(user.photoUrl)
              ? <img src={avatarSrc(user.photoUrl) ?? ''} alt="" className="side-avatar" />
              : <span className="side-avatar side-avatar-fallback">👤</span>}
            <div>
              <div className="side-user-name">{user.fullName}</div>
              <div className="side-user-role">{user.role === 'ADMIN' ? 'አስተዳዳሪ' : user.role === 'SUPERVISOR' ? 'ተቆጣጣሪ' : 'ተሳፋሪ'}</div>
            </div>
          </div>
          <button type="button" className="side-logout" onClick={onLogout}>ውጣ</button>
        </div>
      </aside>

      <div className="app-main">
        <header className="topbar">
          <Link href="/" className="topbar-brand"><img src="/pb.jpg" alt="ወረፋ ሎጎ" /><span>ወረፋ</span></Link>
          <div className="topbar-user">
            {avatarSrc(user.photoUrl)
              ? <img src={avatarSrc(user.photoUrl) ?? ''} alt="" className="topbar-avatar" />
              : <span className="topbar-avatar topbar-avatar-fallback">👤</span>}
            <span className="user-name">{user.fullName}</span>
            <button className="link-btn" type="button" onClick={onLogout}>ውጣ</button>
          </div>
        </header>
        <main className="content">{children}</main>
      </div>

      <nav className="bottom-nav">
        {links.slice(0, 5).map(l => (
          <Link key={l.href + l.label} href={l.href} className={isActive(l.href) ? 'active' : ''}>
            <span className="nav-icon">{l.icon}</span>
            <span>{l.label}</span>
          </Link>
        ))}
      </nav>
    </div>
  );
}
