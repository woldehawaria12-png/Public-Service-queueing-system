'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useCallback, useEffect, useState } from 'react';
import AppShell from '@/components/AppShell';

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string }; token: string };
type Category = { id: string; name: string; subcategories: string; active: boolean; createdAt: string };

const emptyForm = { name: '', subcategories: '' };

export default function ComplaintCategoriesPage() {
  const router = useRouter();
  const [session, setSession] = useState<Session | null>(null);
  const [checked, setChecked] = useState(false);
  const [categories, setCategories] = useState<Category[]>([]);
  const [form, setForm] = useState(emptyForm);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);

  const load = useCallback(async (token: string) => {
    try {
      const res = await fetch(`${API}/complaints/categories`, { headers: { Authorization: `Bearer ${token}` } });
      if (res.ok) setCategories(await res.json());
    } catch { /* ignore */ }
  }, []);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      const data = JSON.parse(raw) as Session;
      if (data.user.role !== 'COMPLAINTS_MANAGER') { router.replace('/complaints/cases'); return; }
      setSession(data);
      void load(data.token);
    } catch {
      router.replace('/login');
    } finally {
      setChecked(true);
    }
  }, [router, load]);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    if (!session) return;
    setLoading(true); setMessage(''); setError('');
    try {
      const subcategories = form.subcategories.split(',').map(s => s.trim()).filter(Boolean);
      const res = await fetch(`${API}/complaints/categories`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${session.token}` },
        body: JSON.stringify({ name: form.name, subcategories })
      });
      const result = await res.json();
      if (!res.ok) throw new Error(Array.isArray(result.message) ? result.message.join(', ') : result.message || 'Request failed.');
      setMessage(`ምድብ "${result.name}" ተፈጥሯል — አሁን በቅሬታ ቅጽ ላይ ይታያል።`);
      setForm(emptyForm);
      await load(session.token);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unexpected error.');
    } finally {
      setLoading(false);
    }
  }

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    router.push('/login');
  }

  if (!checked || !session) return null;

  return (
    <AppShell user={session.user} onLogout={logout}>
      <div className="section-heading">
        <div>
          <h1 style={{ margin: 0 }}>የአቤቱታ ምድብ አስተዳደር</h1>
          <p className="muted" style={{ margin: '4px 0 0' }}>አዲስ ምድብ ከፈጠሩ በቅሬታ ማቅረቢያ ቅጽ ላይ ወዲያውኑ ይታያል።</p>
        </div>
        <Link href="/complaints/cases"><button type="button" className="light">← ተመለስ</button></Link>
      </div>

      <section className="grid">
        <form className="panel" onSubmit={submit}>
          <h2>የአቤቱታ ምድብ ፍጠር</h2>
          <label>የምድብ ስም<input required maxLength={120} value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} placeholder="ለምሳሌ: የአገልግሎት ጥራት" /></label>
          <label>የንዑስ ምድቦች (በኮማ ይለያዩ)
            <textarea rows={3} value={form.subcategories} onChange={e => setForm({ ...form, subcategories: e.target.value })} placeholder="ለምሳሌ: አስቸኳይ አገልግሎት, ግልጽ መረጃ, አስተማማኝነት" style={{ width: '100%', padding: 12, border: '1px solid #cbd5e1', borderRadius: 9, marginTop: 6, font: 'inherit' }} />
          </label>
          <button disabled={loading || !form.name.trim()}>{loading ? 'በመፍጠር ላይ…' : 'ምድብ ፍጠር'}</button>
        </form>

        <div className="panel">
          <h2>የአቤቱታ ምድቦች</h2>
          <p className="muted">{categories.length} ምድቦች</p>
          {categories.length ? (
            <ol className="queue-list">
              {categories.map(c => {
                let subs: string[] = [];
                try { subs = JSON.parse(c.subcategories || '[]'); } catch { /* ignore */ }
                return (
                  <li key={c.id} style={{ gridTemplateColumns: '1fr', alignItems: 'flex-start' }}>
                    <div>
                      <b>{c.name}</b>
                      {subs.length > 0 && <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>{subs.join(' · ')}</div>}
                    </div>
                  </li>
                );
              })}
            </ol>
          ) : <p className="empty">ምንም ምድብ አልተገኘም።</p>}
        </div>
      </section>

      {message && <p className="notice" role="status">{message}</p>}
      {error && <p className="auth-error" role="alert">{error}</p>}
    </AppShell>
  );
}
