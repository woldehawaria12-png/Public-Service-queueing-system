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
        <div className="brand"><img src="/pb.jpg" alt="ወረፋ ሎጎ" className="brand-logo" /> <span>የአስተዳዳሪ ፓነል</span></div>
        <div className="header-auth">
          <span className="user-name">{session.user.fullName}</span>
          <Link href="/">የወረፋ ገጽ</Link>
          <button className="link-btn" type="button" onClick={logout}>ውጣ</button>
        </div>
      </header>

      <section className="hero"><p className="eyebrow">አስተዳደር</p><h1>ስርዓቱን<br/><span>ከአንድ ቦታ ያስተዳድሩ።</span></h1></section>

      <section className="grid">
        <Link href="/admin/buses" className="panel admin-card">
          <h2><img src="/pb.jpg" alt="" className="brand-logo brand-logo-sm" />የአውቶቡስ አስተዳደር</h2>
          <p className="muted">አዲስ አውቶቡሶችን ይመዝገቡ፣ ዝርዝሮችን ያስተካክሉ እና ያንቁ/ያጥፉ።</p>
          <span className="admin-card-link">የአውቶቡስ አስተዳደር ክፈት →</span>
        </Link>
        <Link href="/admin/users" className="panel admin-card">
          <h2>👥 የተጠቃሚ አስተዳደር</h2>
          <p className="muted">ሁሉንም መለያዎች ይመልከቱ፣ ተቆጣጣሪዎችን ይፍጠሩ እና የይለፍ ቃሎችን ያድስቱ።</p>
          <span className="admin-card-link">የተጠቃሚ አስተዳደር ክፈት →</span>
        </Link>
      </section>
    </main>
  );
}
