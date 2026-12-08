'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useCallback, useEffect, useState } from 'react';

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string }; token: string };
type Bus = { id: string; name: string; sideNumber: string; route: string };
type QueueEntry = {
  id: string; queueNumber: number; status: 'WAITING' | 'BOARDING' | 'BOARDED' | 'CANCELLED'; createdAt: string;
  passenger?: { fullName: string; organization: string; phone: string };
  bus?: { id: string; name: string; sideNumber: string; route: string };
};

const STATUS_LABEL: Record<string, string> = { WAITING: 'Waiting', BOARDING: 'Boarding', BOARDED: 'Boarded', CANCELLED: 'Cancelled' };

export default function SupervisorPage() {
  const router = useRouter();
  const [session, setSession] = useState<Session | null>(null);
  const [checked, setChecked] = useState(false);
  const [buses, setBuses] = useState<Bus[]>([]);
  const [busId, setBusId] = useState('');
  const [date, setDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [queues, setQueues] = useState<QueueEntry[]>([]);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState('');

  const authHeaders = useCallback((token: string) => ({ 'Content-Type': 'application/json', Authorization: `Bearer ${token}` }), []);

  const loadQueues = useCallback(async (token: string, bId: string, d: string) => {
    if (!bId) return;
    try {
      const res = await fetch(`${API}/supervisor/queues?busId=${encodeURIComponent(bId)}&date=${encodeURIComponent(d)}`, { headers: { Authorization: `Bearer ${token}` } });
      if (res.ok) setQueues(await res.json());
    } catch { /* ignore */ }
  }, []);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      const data = JSON.parse(raw) as Session;
      if (data.user.role !== 'SUPERVISOR' && data.user.role !== 'ADMIN') { router.replace('/'); return; }
      setSession(data);
      fetch(`${API}/buses`, { headers: { Authorization: `Bearer ${data.token}` } })
        .then(r => (r.ok ? r.json() : []))
        .then((list: Bus[]) => { setBuses(list); if (list[0]) setBusId(list[0].id); })
        .catch(() => {});
    } catch {
      router.replace('/login');
    } finally {
      setChecked(true);
    }
  }, [router]);

  useEffect(() => {
    if (session && busId) void loadQueues(session.token, busId, date);
  }, [session, busId, date, loadQueues]);

  async function setStatus(entry: QueueEntry, status: string) {
    if (!session) return;
    setLoading(entry.id); setMessage(''); setError('');
    try {
      const res = await fetch(`${API}/supervisor/queues/${entry.id}`, {
        method: 'PATCH', headers: authHeaders(session.token), body: JSON.stringify({ status })
      });
      const result = await res.json();
      if (!res.ok) throw new Error(Array.isArray(result.message) ? result.message.join(', ') : result.message || 'Update failed.');
      setMessage(`Queue ${String(entry.queueNumber).padStart(4, '0')} marked as ${STATUS_LABEL[status] ?? status}.`);
      await loadQueues(session.token, busId, date);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unexpected error.');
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
        <div className="brand">🚌 <span>Supervisor — Queue Management</span></div>
        <div className="header-auth">
          <span className="user-name">{session.user.fullName}</span>
          <Link href="/supervisor/reports">Reports</Link>
          <Link href="/">Queue page</Link>
          <button className="link-btn" type="button" onClick={logout}>Sign out</button>
        </div>
      </header>

      <section className="panel">
        <div className="section-heading">
          <div><h2>Bus queue</h2><p className="muted">Manage passenger queue status for a service date.</p></div>
          <div style={{ display: 'flex', gap: 8 }}>
            <select value={busId} onChange={e => setBusId(e.target.value)}>
              <option value="">Select bus</option>
              {buses.map(b => <option key={b.id} value={b.id}>{b.sideNumber} — {b.name} ({b.route})</option>)}
            </select>
            <input type="date" value={date} onChange={e => setDate(e.target.value)} />
          </div>
        </div>

        {queues.length ? (
          <ol className="queue-list">
            {queues.map(q => (
              <li key={q.id}>
                <b>{String(q.queueNumber).padStart(4, '0')}</b>
                <span>{q.passenger?.fullName || 'Passenger'}{q.passenger?.organization ? ` — ${q.passenger.organization}` : ''}<br /><small>{q.passenger?.phone}</small></span>
                <span style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap', justifyContent: 'flex-end' }}>
                  <small>{STATUS_LABEL[q.status]}</small>
                  {q.status === 'WAITING' && <button className="light" type="button" disabled={loading === q.id} onClick={() => void setStatus(q, 'BOARDING')}>Boarding</button>}
                  {(q.status === 'WAITING' || q.status === 'BOARDING') && <button type="button" disabled={loading === q.id} onClick={() => void setStatus(q, 'BOARDED')}>Boarded</button>}
                  {q.status !== 'BOARDED' && q.status !== 'CANCELLED' && <button className="light" type="button" disabled={loading === q.id} onClick={() => void setStatus(q, 'CANCELLED')}>Cancel</button>}
                </span>
              </li>
            ))}
          </ol>
        ) : <p className="empty">No queue entries for this bus and date.</p>}
      </section>

      {message && <p className="notice" role="status">{message}</p>}
      {error && <p className="auth-error" role="alert">{error}</p>}
    </main>
  );
}
