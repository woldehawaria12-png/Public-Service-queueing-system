'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect, useState } from 'react';

const AUTH_KEY = 'busqueue_auth';
type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string }; token: string };

export default function AdminPage() {
  const router = useRouter();
  const [session, setSession] = useState<Session | null>(null);
  const [checked, setChecked] = useState(false);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      const data = JSON.parse(raw) as Session;
      if (data.user.role !== 'ADMIN') { router.replace('/'); return; }
      setSession(data);
    } catch {
      router.replace('/login');
    } finally {
      setChecked(true);
    }
  }, [router]);

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    router.push('/login');
  }

  if (!checked || !session) return null;

  return (
    <main className="shell">
      <header>
        <div className="brand">🚌 <span>Admin Panel</span></div>
        <div className="header-auth">
          <span className="user-name">{session.user.fullName}</span>
          <Link href="/">Queue page</Link>
          <button className="link-btn" type="button" onClick={logout}>Sign out</button>
        </div>
      </header>

      <section className="hero"><p className="eyebrow">ADMINISTRATION</p><h1>Manage the system<br/><span>from one place.</span></h1></section>

      <section className="grid">
        <Link href="/admin/buses" className="panel admin-card">
          <h2>🚌 Bus management</h2>
          <p className="muted">Register new buses, edit details and activate or deactivate them.</p>
          <span className="admin-card-link">Open bus management →</span>
        </Link>
        <Link href="/admin/users" className="panel admin-card">
          <h2>👥 User management</h2>
          <p className="muted">View all accounts, create supervisors and reset passwords.</p>
          <span className="admin-card-link">Open user management →</span>
        </Link>
      </section>
    </main>
  );
}
