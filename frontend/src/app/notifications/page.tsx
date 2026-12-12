'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useCallback, useEffect, useState } from 'react';
import AppShell from '@/components/AppShell';

type Notification = { id: string; title: string; message: string; link?: string | null; read: boolean; createdAt: string };
type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string; photoUrl?: string | null }; token: string };

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

export default function NotificationsPage() {
  const [session, setSession] = useState<Session | null>(null);
  const [items, setItems] = useState<Notification[]>([]);
  const router = useRouter();

  const load = useCallback(async (token: string) => {
    try {
      const res = await fetch(`${API}/notifications`, { headers: { Authorization: `Bearer ${token}` } });
      if (res.ok) setItems(await res.json());
    } catch { /* ignore */ }
  }, []);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      const data = JSON.parse(raw) as Session;
      setSession(data);
      void load(data.token);
    } catch { router.replace('/login'); }
  }, [router, load]);

  async function markRead(n: Notification) {
    if (n.read || !session) return;
    await fetch(`${API}/notifications/${n.id}/read`, { method: 'POST', headers: { Authorization: `Bearer ${session.token}` } });
    setItems(prev => prev.map(x => x.id === n.id ? { ...x, read: true } : x));
  }

  async function markAll() {
    if (!session) return;
    await fetch(`${API}/notifications/read-all`, { method: 'POST', headers: { Authorization: `Bearer ${session.token}` } });
    setItems(prev => prev.map(x => ({ ...x, read: true })));
  }

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    router.replace('/login');
  }

  if (!session) return null;

  return (
    <AppShell user={session.user} onLogout={logout}>
      <div className="section-heading">
        <div>
          <h1 style={{ margin: 0 }}>ማሳወቂያዎች</h1>
          <p className="muted" style={{ margin: '4px 0 0' }}>{items.filter(i => !i.read).length} ያልተነበቡ ማሳወቂያዎች</p>
        </div>
        <button type="button" className="light" onClick={markAll}>ሁሉንም እንደተነበበ ምልክት አድርግ</button>
      </div>

      <div className="panel">
        {items.length === 0 ? <p className="empty">ማሳወቂያዎች የሉም።</p> : (
          <ul className="queue-list">
            {items.map(n => (
              <li key={n.id} style={{ gridTemplateColumns: '1fr auto', background: n.read ? undefined : '#f0f6ff', borderRadius: 10, padding: '12px 14px' }}>
                <div onClick={() => markRead(n)} style={{ cursor: 'pointer' }}>
                  <b>{!n.read && <span style={{ color: 'var(--blue)' }}>● </span>}{n.title}</b>
                  <div>{n.message}</div>
                  <small className="muted">{new Date(n.createdAt).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })}</small>
                </div>
                {n.link && <Link href={n.link} className="admin-card-link" style={{ alignSelf: 'center' }}>ክፈት →</Link>}
              </li>
            ))}
          </ul>
        )}
      </div>
    </AppShell>
  );
}
