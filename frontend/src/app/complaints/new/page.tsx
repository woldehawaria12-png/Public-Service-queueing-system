'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect, useState } from 'react';
import AppShell from '@/components/AppShell';

type Category = { id: string; name: string; subcategories: string };
type Bus = { id: string; name: string; sideNumber: string; route: string };
type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string; photoUrl?: string | null }; token: string };
type Created = { complaintNumber: string; pin: string };

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

export default function NewComplaintPage() {
  const [session, setSession] = useState<Session | null>(null);
  const [categories, setCategories] = useState<Category[]>([]);
  const [buses, setBuses] = useState<Bus[]>([]);
  const [form, setForm] = useState({
    category: '', subcategory: '', subject: '', description: '', busId: '',
    route: '', incidentDate: '', incidentTime: '', location: '', severity: 'MEDIUM', priority: 'NORMAL'
  });
  const [created, setCreated] = useState<Created | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);
  const router = useRouter();

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      const data = JSON.parse(raw) as Session;
      if (data.user.role !== 'PASSENGER') { router.replace('/'); return; }
      setSession(data);
      load(data.token);
    } catch { router.replace('/login'); }
  }, [router]);

  async function load(token: string) {
    try {
      const [cRes, bRes] = await Promise.all([
        fetch(`${API}/complaints/categories`, { headers: { Authorization: `Bearer ${token}` } }),
        fetch(`${API}/buses`, { headers: { Authorization: `Bearer ${token}` } })
      ]);
      if (cRes.ok) setCategories(await cRes.json());
      if (bRes.ok) setBuses(await bRes.json());
    } catch { setError('ውሂብ መጫን አልተቻለም።'); }
  }

  const selectedCategory = categories.find(c => c.name.trim().toLowerCase() === form.category.trim().toLowerCase());
  const subcategories: string[] = selectedCategory ? JSON.parse(selectedCategory.subcategories || '[]') : [];

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setError('');
    setLoading(true);
    try {
      const res = await fetch(`${API}/complaints`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${session!.token}` },
        body: JSON.stringify({
          ...form,
          categoryId: selectedCategory?.id,
          categoryName: selectedCategory ? undefined : form.category.trim(),
          category: undefined,
          busId: form.busId || undefined,
          subcategory: form.subcategory || undefined,
          route: form.route || undefined,
          incidentDate: form.incidentDate || undefined,
          incidentTime: form.incidentTime || undefined,
          location: form.location || undefined
        })
      });
      const data = await res.json();
      if (!res.ok) throw new Error(data.message || 'አቤቱታ መላክ አልተቻለም።');
      setCreated({ complaintNumber: data.complaintNumber, pin: data.pin });
    } catch (err) {
      setError(err instanceof Error ? err.message : 'አቤቱታ መላክ አልተቻለም።');
    } finally { setLoading(false); }
  }

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    router.replace('/login');
  }

  if (!session) return null;

  if (created) {
    return (
      <AppShell user={session.user} onLogout={logout}>
        <div className="panel" style={{ maxWidth: 560, margin: '40px auto', textAlign: 'center' }}>
          <h1>አቤቱታዎ ተልኳል ✓</h1>
          <p className="muted">የእርስዎን ቁጥር እና PIN ያስቀምጡ — ሁኔታውን ለመከታተል ያስፈልጋል።</p>
          <div style={{ background: '#f8faff', border: '1px solid var(--line)', borderRadius: 14, padding: '20px', margin: '18px 0' }}>
            <div style={{ fontSize: 13, color: 'var(--muted)' }}>የአቤቱታ ቁጥር</div>
            <div style={{ fontSize: 26, fontWeight: 800, color: 'var(--blue)' }}>{created.complaintNumber}</div>
            <div style={{ fontSize: 13, color: 'var(--muted)', marginTop: 10 }}>PIN</div>
            <div style={{ fontSize: 26, fontWeight: 800, letterSpacing: 4 }}>{created.pin}</div>
          </div>
          <div style={{ display: 'flex', gap: 10, justifyContent: 'center', flexWrap: 'wrap' }}>
            <Link href="/complaints/track"><button type="button" className="light">ሁኔታ ክታተል</button></Link>
            <Link href="/complaints"><button type="button">ወደ አቤቱታዎቼ</button></Link>
          </div>
        </div>
      </AppShell>
    );
  }

  return (
    <AppShell user={session.user} onLogout={logout}>
      <div className="section-heading">
        <div>
          <h1 style={{ margin: 0 }}>አዲስ አቤቱታ</h1>
          <p className="muted" style={{ margin: '4px 0 0' }}>ስለ አገልግሎት ችግርዎን በዝርዝር ይግለጹ</p>
        </div>
        <Link href="/complaints"><button type="button" className="light">← ተመለስ</button></Link>
      </div>

      <div className="panel" style={{ maxWidth: 720 }}>
        <form onSubmit={submit}>
          {error && <p className="auth-error">{error}</p>}

          <label>የአቤቱታ ምድብ *
            <input required maxLength={120} list="complaint-categories" value={form.category} onChange={e => setForm({ ...form, category: e.target.value, subcategory: '' })} placeholder="ምድብ ይምረጡ ወይም ይጻፉ…" />
            <datalist id="complaint-categories">
              {categories.map(c => <option key={c.id} value={c.name} />)}
            </datalist>
          </label>

          {subcategories.length > 0 && (
            <label>የንዑስ ምድብ
              <select value={form.subcategory} onChange={e => setForm({ ...form, subcategory: e.target.value })}>
                <option value="">ይምረጡ…</option>
                {subcategories.map(s => <option key={s} value={s}>{s}</option>)}
              </select>
            </label>
          )}

          <label>ርዕስ *<input required minLength={3} maxLength={200} value={form.subject} onChange={e => setForm({ ...form, subject: e.target.value })} placeholder="ስለት አቤቱታ ነው?" /></label>

          <label>ዝርዝር መግለጫ *<textarea required minLength={10} maxLength={5000} rows={5} value={form.description} onChange={e => setForm({ ...form, description: e.target.value })} placeholder="ምን እንደተከሰተ በዝርዝር ይግለጹ…" style={{ width: '100%', padding: 12, border: '1px solid #cbd5e1', borderRadius: 9, marginTop: 6, font: 'inherit' }} /></label>

          <div className="grid" style={{ gridTemplateColumns: '1fr 1fr', gap: 12 }}>
            <label>አውቶቡስ (ካለ)
              <select value={form.busId} onChange={e => setForm({ ...form, busId: e.target.value })}>
                <option value="">አይወስንም</option>
                {buses.map(b => <option key={b.id} value={b.id}>{b.sideNumber} · {b.name} · {b.route}</option>)}
              </select>
            </label>
            <label>መንገድ / መድረሻ<input maxLength={200} value={form.route} onChange={e => setForm({ ...form, route: e.target.value })} placeholder="ለምሳሌ: አዲስ አበባ - ባህር ዳር" /></label>
            <label>የክስተቱ ቀን<input type="date" value={form.incidentDate} onChange={e => setForm({ ...form, incidentDate: e.target.value })} /></label>
            <label>የክስተቱ ሰዓት<input type="time" value={form.incidentTime} onChange={e => setForm({ ...form, incidentTime: e.target.value })} /></label>
            <label>ቦታ<input maxLength={200} value={form.location} onChange={e => setForm({ ...form, location: e.target.value })} placeholder="ጣቢያ / አካባቢ" /></label>
            <label>አስቸኳይነት
              <select value={form.severity} onChange={e => setForm({ ...form, severity: e.target.value })}>
                <option value="LOW">ዝቅተኛ</option><option value="MEDIUM">መካከለኛ</option>
                <option value="HIGH">ከፍተኛ</option><option value="CRITICAL">አስከፊል</option>
              </select>
            </label>
            <label>ቅድሚያ ደረጃ
              <select value={form.priority} onChange={e => setForm({ ...form, priority: e.target.value })}>
                <option value="LOW">ዝቅተኛ</option><option value="NORMAL">መደበኛ</option>
                <option value="HIGH">ከፍተኛ</option><option value="URGENT">አስቸኳይ</option>
              </select>
            </label>
          </div>

          <button type="submit" disabled={loading || !form.category.trim() || !form.subject || form.description.length < 10} style={{ marginTop: 18, width: '100%' }}>
            {loading ? 'በመላክ ላይ…' : 'አቤቱታ አስገባ'}
          </button>
        </form>
      </div>
    </AppShell>
  );
}
