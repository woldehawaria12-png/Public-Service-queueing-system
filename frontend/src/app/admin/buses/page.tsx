'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useCallback, useEffect, useState } from 'react';

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string }; token: string };
type Bus = { id: string; name: string; sideNumber: string; plateNumber: string; busType: string; route: string; capacity: number; driverFullName: string | null; driverPhone: string | null; active: boolean };

const emptyBus = { name: '', sideNumber: '', plateNumber: '', route: '', capacity: '60', driverFullName: '', driverPhone: '' };

export default function AdminBusesPage() {
  const router = useRouter();
  const [session, setSession] = useState<Session | null>(null);
  const [checked, setChecked] = useState(false);
  const [buses, setBuses] = useState<Bus[]>([]);
  const [form, setForm] = useState(emptyBus);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState('');

  const headers = useCallback((token: string) => ({ 'Content-Type': 'application/json', Authorization: `Bearer ${token}` }), []);

  const loadBuses = useCallback(async (token: string) => {
    try {
      const res = await fetch(`${API}/admin/buses`, { headers: { Authorization: `Bearer ${token}` } });
      if (res.ok) setBuses(await res.json());
    } catch { /* ignore */ }
  }, []);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      const data = JSON.parse(raw) as Session;
      if (data.user.role !== 'ADMIN') { router.replace('/'); return; }
      setSession(data);
      void loadBuses(data.token);
    } catch {
      router.replace('/login');
    } finally {
      setChecked(true);
    }
  }, [router, loadBuses]);

  function notify(kind: 'ok' | 'err', text: string) {
    if (kind === 'ok') { setMessage(text); setError(''); } else { setError(text); setMessage(''); }
  }

  async function createBus(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (!session) return;
    setLoading('create'); notify('ok', '');
    try {
      const res = await fetch(`${API}/admin/buses`, {
        method: 'POST', headers: headers(session.token),
        body: JSON.stringify({ ...form, capacity: Number(form.capacity) || undefined, driverFullName: form.driverFullName || undefined, driverPhone: form.driverPhone || undefined })
      });
      const result = await res.json();
      if (!res.ok) throw new Error(Array.isArray(result.message) ? result.message.join(', ') : result.message || 'Request failed.');
      notify('ok', 'አውቶቡሱ በተሳካ ሁኔታ ተመዝግቧል።');
      setForm(emptyBus);
      await loadBuses(session.token);
    } catch (err) {
      notify('err', err instanceof Error ? err.message : 'Unexpected error.');
    } finally {
      setLoading('');
    }
  }

  async function toggleActive(bus: Bus) {
    if (!session) return;
    setLoading(bus.id); notify('ok', '');
    try {
      const res = await fetch(`${API}/admin/buses/${bus.id}`, {
        method: 'PATCH', headers: headers(session.token),
        body: JSON.stringify({ active: !bus.active })
      });
      const result = await res.json();
      if (!res.ok) throw new Error(Array.isArray(result.message) ? result.message.join(', ') : result.message || 'Request failed.');
      notify('ok', `አውቶቡስ ${bus.sideNumber} ${bus.active ? 'ተጥፍቷል' : 'ተነቅቷል'}።`);
      await loadBuses(session.token);
    } catch (err) {
      notify('err', err instanceof Error ? err.message : 'Unexpected error.');
    } finally {
      setLoading('');
    }
  }

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    router.push('/login');
  }

  if (!checked || !session) return null;

  return (
    <main className="shell">
      <header>
        <div className="brand"><img src="/pb.jpg" alt="ወረፋ ሎጎ" className="brand-logo" /> <span>የአውቶቡስ አስተዳደር</span></div>
        <div className="header-auth">
          <span className="user-name">{session.user.fullName}</span>
          <Link href="/admin">አስተዳዳሪ</Link>
          <Link href="/">የወረፋ ገጽ</Link>
          <button className="link-btn" type="button" onClick={logout}>ውጣ</button>
        </div>
      </header>

      <section className="grid">
        <form className="panel" onSubmit={createBus}>
          <h2>አውቶቡስ ይመዝገቡ</h2>
          <p className="muted">አዲስ አውቶቡስ ወደ ስርዓቱ ያክሉ።</p>
          <label>ስም<input required value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} /></label>
          <label>የጎን ቁጥር (4 አሃዞች)<input required value={form.sideNumber} onChange={e => setForm({ ...form, sideNumber: e.target.value })} maxLength={4} placeholder="1001" /></label>
          <label>የፕሌት ቁጥር<input required value={form.plateNumber} onChange={e => setForm({ ...form, plateNumber: e.target.value })} /></label>
          <label>መንገድ<input required value={form.route} onChange={e => setForm({ ...form, route: e.target.value })} /></label>
          <label>አቅም<input type="number" min={1} max={200} value={form.capacity} onChange={e => setForm({ ...form, capacity: e.target.value })} /></label>
          <label>የሾፌር ስም<input value={form.driverFullName} onChange={e => setForm({ ...form, driverFullName: e.target.value })} /></label>
          <label>የሾፌር ስልክ<input value={form.driverPhone} onChange={e => setForm({ ...form, driverPhone: e.target.value })} /></label>
          <button disabled={loading === 'create'}>{loading === 'create' ? 'በመመዝገብ ላይ…' : 'አውቶቡስ ይመዝገቡ'}</button>
        </form>

        <section className="panel">
          <div className="section-heading"><div><h2>ሁሉም አውቶቡሶች</h2><p className="muted">{buses.length} አውቶቡስ</p></div>
            <button className="light" type="button" onClick={() => session && void loadBuses(session.token)}>አድስ</button></div>
          {buses.length ? (
            <ol className="queue-list">
              {buses.map(bus => (
                <li key={bus.id}>
                  <b>{bus.sideNumber}</b>
                  <span>{bus.name} — {bus.route}<br /><small>{bus.plateNumber} · አቅም {bus.capacity} · {bus.driverFullName || 'ሾፌር የለም'}</small></span>
                  <span style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
                    <small>{bus.active ? 'ንቁ' : 'ንቁ ያልሆነ'}</small>
                    <button className="light" type="button" disabled={loading === bus.id} onClick={() => void toggleActive(bus)}>
                      {bus.active ? 'አጥፋ' : 'አንቃ'}
                    </button>
                  </span>
                </li>
              ))}
            </ol>
          ) : <p className="empty">እስካሁን ምንም አውቶቡስ አልተመዘገበም።</p>}
        </section>
      </section>

      {message && <p className="notice" role="status">{message}</p>}
      {error && <p className="auth-error" role="alert">{error}</p>}
    </main>
  );
}
