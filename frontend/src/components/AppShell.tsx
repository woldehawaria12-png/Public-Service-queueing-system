'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { useEffect, useState } from 'react';
import type { ReactNode } from 'react';

type ShellUser = { fullName: string; role: string; photoUrl?: string | null };

const API_ORIGIN = (process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api').replace(/\/api\/?$/, '');
const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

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
    { href: '/complaints/categories', label: 'የአቤቱታ ምድብ', icon: '🏷️' },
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
  const [unread, setUnread] = useState(0);

  useEffect(() => {
    let cancelled = false;
    async function poll() {
      try {
        const raw = localStorage.getItem(AUTH_KEY);
        if (!raw) return;
        const { token } = JSON.parse(raw);
        const res = await fetch(`${API}/notifications/unread-count`, { headers: { Authorization: `Bearer ${token}` } });
        if (res.ok && !cancelled) setUnread((await res.json()) as number);
      } catch { /* ignore */ }
    }
    void poll();
    const t = setInterval(poll, 60000);
    return () => { cancelled = true; clearInterval(t); };
  }, [pathname]);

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
            <Link href="/notifications" className="notif-bell" aria-label="ማሳወቂያዎች" style={{ position: 'relative', textDecoration: 'none', fontSize: 20 }}>
              🔔
              {unread > 0 && <span style={{ position: 'absolute', top: -6, right: -8, background: '#e11d48', color: '#fff', borderRadius: 999, fontSize: 10, fontWeight: 800, padding: '1px 5px', minWidth: 16, textAlign: 'center' }}>{unread > 99 ? '99+' : unread}</span>}
            </Link>
            {avatarSrc(user.photoUrl)
              ? <img src={avatarSrc(user.photoUrl) ?? ''} alt="" className="topbar-avatar" onError={e => { e.currentTarget.style.display = 'none'; e.currentTarget.insertAdjacentHTML('afterend', '<span class="topbar-avatar topbar-avatar-fallback">👤</span>'); }} />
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
