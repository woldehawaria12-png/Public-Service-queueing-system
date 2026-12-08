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
      notify('ok', 'Bus registered successfully.');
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
      notify('ok', `Bus ${bus.sideNumber} ${bus.active ? 'deactivated' : 'activated'}.`);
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
        <div className="brand">🚌 <span>Bus Management</span></div>
        <div className="header-auth">
          <span className="user-name">{session.user.fullName}</span>
          <Link href="/admin">Admin</Link>
          <Link href="/">Queue page</Link>
          <button className="link-btn" type="button" onClick={logout}>Sign out</button>
        </div>
      </header>

      <section className="grid">
        <form className="panel" onSubmit={createBus}>
          <h2>Register a bus</h2>
          <p className="muted">Add a new bus to the system.</p>
          <label>Name<input required value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} /></label>
          <label>Side number (4 digits)<input required value={form.sideNumber} onChange={e => setForm({ ...form, sideNumber: e.target.value })} maxLength={4} placeholder="1001" /></label>
          <label>Plate number<input required value={form.plateNumber} onChange={e => setForm({ ...form, plateNumber: e.target.value })} /></label>
          <label>Route<input required value={form.route} onChange={e => setForm({ ...form, route: e.target.value })} /></label>
          <label>Capacity<input type="number" min={1} max={200} value={form.capacity} onChange={e => setForm({ ...form, capacity: e.target.value })} /></label>
          <label>Driver name<input value={form.driverFullName} onChange={e => setForm({ ...form, driverFullName: e.target.value })} /></label>
          <label>Driver phone<input value={form.driverPhone} onChange={e => setForm({ ...form, driverPhone: e.target.value })} /></label>
          <button disabled={loading === 'create'}>{loading === 'create' ? 'Registering…' : 'Register bus'}</button>
        </form>

        <section className="panel">
          <div className="section-heading"><div><h2>All buses</h2><p className="muted">{buses.length} bus(es)</p></div>
            <button className="light" type="button" onClick={() => session && void loadBuses(session.token)}>Refresh</button></div>
          {buses.length ? (
            <ol className="queue-list">
              {buses.map(bus => (
                <li key={bus.id}>
                  <b>{bus.sideNumber}</b>
                  <span>{bus.name} — {bus.route}<br /><small>{bus.plateNumber} · cap {bus.capacity} · {bus.driverFullName || 'no driver'}</small></span>
                  <span style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
                    <small>{bus.active ? 'Active' : 'Inactive'}</small>
                    <button className="light" type="button" disabled={loading === bus.id} onClick={() => void toggleActive(bus)}>
                      {bus.active ? 'Deactivate' : 'Activate'}
                    </button>
                  </span>
                </li>
              ))}
            </ol>
          ) : <p className="empty">No buses registered yet.</p>}
        </section>
      </section>

      {message && <p className="notice" role="status">{message}</p>}
      {error && <p className="auth-error" role="alert">{error}</p>}
    </main>
  );
}
