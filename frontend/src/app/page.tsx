'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect, useState } from 'react';

type Bus = { id: string; name: string; sideNumber: string; route: string; capacity: number };
type Passenger = { fullName: string; organization: string; photoUrl?: string | null };
type Queue = {
  id: string; queueNumber: number; status: string; createdAt: string; serviceDate?: string;
  passenger?: Passenger;
  bus?: { id: string; name: string; sideNumber: string; route: string };
};
type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string; photoUrl?: string | null }; token: string };
const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const API_ORIGIN = API.replace(/\/api\/?$/, '');
const AUTH_KEY = 'busqueue_auth';
const TICKET_WINDOW_MS = 60 * 60 * 1000;

function photoSrc(url?: string | null) {
  if (!url) return null;
  return url.startsWith('http') ? url : `${API_ORIGIN}${url}`;
}

function fmtDate(iso: string) {
  return new Date(iso).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
}

export default function HomePage() {
  const [buses, setBuses] = useState<Bus[]>([]);
  const [busId, setBusId] = useState('');
  const [passengerId, setPassengerId] = useState('');
  const [session, setSession] = useState<Session | null>(null);
  const [queues, setQueues] = useState<Queue[]>([]);
  const [myQueues, setMyQueues] = useState<Queue[]>([]);
  const [message, setMessage] = useState('');
  const [loading, setLoading] = useState(false);
  const router = useRouter();

  const [sessionChecked, setSessionChecked] = useState(false);

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (raw) {
        const data = JSON.parse(raw) as Session;
        setSession(data);
        setPassengerId(data.user.id);
      } else {
        router.replace('/login');
      }
    } catch {
      router.replace('/login');
    } finally {
      setSessionChecked(true);
    }
  }, [router]);

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    setSession(null);
    setPassengerId('');
    router.push('/login');
  }

  async function loadBuses() {
    try {
      const response = await fetch(`${API}/buses`);
      if (!response.ok) throw new Error('Could not load buses. Check that the backend is running.');
      const data: Bus[] = await response.json(); setBuses(data); if (data[0]) setBusId(data[0].id);
    } catch (error) { setMessage(error instanceof Error ? error.message : 'API connection failed.'); }
  }
  async function loadQueue() {
    try { const response = await fetch(`${API}/queues`); if (response.ok) setQueues(await response.json()); }
    catch { /* API may still be starting */ }
  }
  async function loadMine() {
    if (!passengerId) return;
    try {
      const response = await fetch(`${API}/queues/mine?passengerId=${encodeURIComponent(passengerId)}`);
      if (response.ok) setMyQueues(await response.json());
    } catch { /* ignore */ }
  }
  useEffect(() => { void loadBuses(); }, []);
  useEffect(() => { void loadQueue(); }, []);
  useEffect(() => { if (session) void loadMine(); }, [session, passengerId]);

  async function createQueue(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault(); setMessage(''); setLoading(true);
    try {
      const response = await fetch(`${API}/queues`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ busId, passengerId }) });
      const result = await response.json();
      if (!response.ok) throw new Error(result.message || 'Queue creation failed.');
      setMessage(`Queue created successfully. Your number is ${String(result.queueNumber).padStart(4, '0')}.`);
      await Promise.all([loadQueue(), loadMine()]);
    } catch (error) { setMessage(error instanceof Error ? error.message : 'Unexpected error.'); }
    finally { setLoading(false); }
  }

  const now = Date.now();
  const activeTicket = myQueues.find(q => (q.status === 'WAITING' || q.status === 'BOARDING') && now - new Date(q.createdAt).getTime() < TICKET_WINDOW_MS) ?? null;
  const history = myQueues.filter(q => q.id !== activeTicket?.id);

  if (!sessionChecked || !session) return null;

  return <main className="shell">
    <header><div className="brand">🚌 <span>Bus Queue & Ticketing</span></div>
      <div className="header-auth">
        {session.user.photoUrl && <img src={photoSrc(session.user.photoUrl) ?? ''} alt="" className="header-avatar" />}
        <span className="user-name">{session.user.fullName}</span>{session.user.role === 'ADMIN' && <Link href="/admin">Admin</Link>}{(session.user.role === 'SUPERVISOR' || session.user.role === 'ADMIN') && <Link href="/supervisor">Supervisor</Link>}<button className="link-btn" type="button" onClick={logout}>Sign out</button>
      </div>
    </header>
    {activeTicket && (
      <section className="ticket-card">
        <div className="ticket-number">{String(activeTicket.queueNumber).padStart(4, '0')}</div>
        <div className="ticket-photo">
          {photoSrc(activeTicket.passenger?.photoUrl) ? <img src={photoSrc(activeTicket.passenger?.photoUrl) ?? ''} alt="" /> : <span>👤</span>}
        </div>
        <div className="ticket-info">
          <h2>{activeTicket.passenger?.fullName || session.user.fullName}</h2>
          <p>{activeTicket.passenger?.organization || session.user.organization || '—'}</p>
          <p className="muted">{activeTicket.bus ? `${activeTicket.bus.sideNumber} — ${activeTicket.bus.name} · ${activeTicket.bus.route}` : ''}</p>
          <p className="muted">Status: <strong>{activeTicket.status}</strong> · Created {fmtDate(activeTicket.createdAt)}</p>
        </div>
        <div className="ticket-status">WAITING</div>
      </section>
    )}

    <section className="grid">
      <form className="panel" onSubmit={createQueue}><h2>Create a queue</h2>
        <p className="muted">Joining as <strong>{session.user.fullName}</strong>{session.user.organization ? ` (${session.user.organization})` : ''}.</p>
        <label>Bus<select required value={busId} onChange={e => setBusId(e.target.value)}><option value="">Select bus</option>{buses.map(bus => <option key={bus.id} value={bus.id}>{bus.sideNumber} — {bus.name} ({bus.route})</option>)}</select></label>
        <button disabled={loading || !busId || !passengerId}>{loading ? 'Creating…' : 'ወንበር ቁጥር ቁረጥ'}</button>
        {message && <p className="notice" role="status">{message}</p>}
      </form>
      <section className="panel"><div className="section-heading"><div><h2>Current bus queue</h2><p className="muted">{queues.length} queues today · All buses · Ordered by queue number</p></div><button className="light" type="button" onClick={loadQueue}>Refresh</button></div>
        {queues.length ? (
          <div className="queue-list-all">
            {queues.map(q => (
              <div key={q.id} className="queue-row">
                <span className="queue-row-number">{String(q.queueNumber).padStart(4, '0')}</span>
                <span className="queue-row-photo">
                  {photoSrc(q.passenger?.photoUrl) ? <img src={photoSrc(q.passenger?.photoUrl) ?? ''} alt="" /> : <span>👤</span>}
                </span>
                <span className="queue-row-info">
                  <strong>{q.passenger?.fullName || 'Passenger'}</strong>
                  <small className="muted">{q.passenger?.organization || '—'}</small>
                </span>
                <span className="queue-row-bus muted">{q.bus ? `${q.bus.sideNumber} — ${q.bus.name}` : '—'}</span>
                <span className={`queue-card-status status-${(q.status || '').toLowerCase()}`}>{q.status}</span>
              </div>
            ))}
          </div>
        ) : <p className="empty">No queue entries yet today.</p>}
      </section>
    </section>

    <section className="panel">
      <div className="section-heading"><div><h2>My queue history</h2><p className="muted">Past tickets and completed queues</p></div>
        <button className="light" type="button" onClick={loadMine}>Refresh</button></div>
      {history.length ? (
        <table className="history-table">
          <thead><tr><th>Ticket</th><th>Date</th><th>Bus</th><th>Status</th></tr></thead>
          <tbody>
            {history.map(q => (
              <tr key={q.id}>
                <td><b>{String(q.queueNumber).padStart(4, '0')}</b></td>
                <td>{fmtDate(q.createdAt)}</td>
                <td>{q.bus ? `${q.bus.sideNumber} — ${q.bus.name}` : '—'}</td>
                <td>{q.status}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p className="empty">No history yet. Your ticket will appear here 1 hour after creation.</p>}
    </section>
    <footer>For development use. Authentication, admin screens and deployment configuration are the next implementation steps.</footer>
  </main>;
}
