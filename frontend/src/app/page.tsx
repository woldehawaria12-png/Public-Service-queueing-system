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
const STATUS_LABEL: Record<string, string> = { WAITING: 'በመጠባበቅ ላይ', BOARDING: 'በመሳፈር ላይ', BOARDED: 'ተሳፍሯል', CANCELLED: 'ተሰርዟል' };

function photoSrc(url?: string | null) {
  if (!url) return null;
  return url.startsWith('http') ? url : `${API_ORIGIN}${url}`;
}

function fmtDate(iso: string) {
  return new Date(iso).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
}

function fmtTimeMs(iso: string) {
  const d = new Date(iso);
  const p = (n: number, l = 2) => String(n).padStart(l, '0');
  return `${p(d.getHours())}:${p(d.getMinutes())}:${p(d.getSeconds())}.${p(d.getMilliseconds(), 3)}`;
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
    <header><div className="brand"><img src="/pb.jpg" alt="ወረፋ ሎጎ" className="brand-logo" /> <span>የአውቶቡስ ወረፋ እና ቲኬት</span></div>
      <div className="header-auth">
        {session.user.photoUrl && <img src={photoSrc(session.user.photoUrl) ?? ''} alt="" className="header-avatar" />}
        <span className="user-name">{session.user.fullName}</span>{session.user.role === 'ADMIN' && <Link href="/admin">አስተዳዳሪ</Link>}{(session.user.role === 'SUPERVISOR' || session.user.role === 'ADMIN') && <Link href="/supervisor">ተቆጣጣሪ</Link>}<button className="link-btn" type="button" onClick={logout}>ውጣ</button>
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
          <p className="muted">ሁኔታ፦ <strong>{STATUS_LABEL[activeTicket.status] ?? activeTicket.status}</strong> · የተፈጠረበት 🕐 {fmtTimeMs(activeTicket.createdAt)}</p>
        </div>
        <div className="ticket-status">{STATUS_LABEL[activeTicket.status] ?? activeTicket.status}</div>
      </section>
    )}

    <section className="grid">
      <form className="panel" onSubmit={createQueue}><h2>ወረፋ ፍጠር</h2>
        <p className="muted">በመልክ የተመዘገቡት <strong>{session.user.fullName}</strong>{session.user.organization ? ` (${session.user.organization})` : ''}።</p>
        <label>አውቶቡስ<select required value={busId} onChange={e => setBusId(e.target.value)}><option value="">አውቶቡስ ይምረጡ</option>{buses.map(bus => <option key={bus.id} value={bus.id}>{bus.sideNumber} — {bus.name} ({bus.route})</option>)}</select></label>
        <button disabled={loading || !busId || !passengerId}>{loading ? 'በመፍጠር ላይ…' : 'ወንበር ቁጥር ቁረጥ'}</button>
        {message && <p className="notice" role="status">{message}</p>}
      </form>
    </section>

    <section className="panel"><div className="section-heading"><div><h2>የአሁኑ የአውቶቡስ ወረፋ</h2><p className="muted">{queues.length} ወረፋዎች ዛሬ · ሁሉም አውቶቡሶች · የመጨረሻ 1 ሰዓት ውስጥ የተፈጠሩት ብቻ ይታያሉ</p></div><button className="light" type="button" onClick={loadQueue}>አድስ</button></div>
        {queues.length ? (
          <table className="history-table">
            <thead><tr><th>ቁጥር</th><th>ተሳፋሪ</th><th>የተፈጠረበት ሰዓት</th><th>አውቶቡስ</th><th>ሁኔታ</th></tr></thead>
            <tbody>
              {queues.map(q => (
                <tr key={q.id}>
                  <td><b>{String(q.queueNumber).padStart(4, '0')}</b></td>
                  <td>
                    <span className="queue-row-passenger">
                      <span className="queue-row-photo">
                        {photoSrc(q.passenger?.photoUrl) ? <img src={photoSrc(q.passenger?.photoUrl) ?? ''} alt="" /> : <span>👤</span>}
                      </span>
                      <span>{q.passenger?.fullName || 'ተሳፋሪ'}<br /><small className="muted">{q.passenger?.organization || '—'}</small></span>
                    </span>
                  </td>
                  <td><code>{fmtTimeMs(q.createdAt)}</code></td>
                  <td>{q.bus ? `${q.bus.sideNumber} — ${q.bus.name}` : '—'}</td>
                  <td><span className={`queue-card-status status-${(q.status || '').toLowerCase()}`}>{STATUS_LABEL[q.status] ?? q.status}</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        ) : <p className="empty">ዛሬ ምንም ወረፋ የለም።</p>}
    </section>

    <section className="panel">
      <div className="section-heading"><div><h2>የእኔ የወረፋ ታሪክ</h2><p className="muted">ያለፉ ቲኬቶች እና የተጠናቀቁ ወረፋዎች</p></div>
        <button className="light" type="button" onClick={loadMine}>አድስ</button></div>
      {history.length ? (
        <table className="history-table">
          <thead><tr><th>ቲኬት</th><th>ቀን</th><th>የተፈጠረበት ሰዓት</th><th>አውቶቡስ</th><th>ሁኔታ</th></tr></thead>
          <tbody>
            {history.map(q => (
              <tr key={q.id}>
                <td><b>{String(q.queueNumber).padStart(4, '0')}</b></td>
                <td>{fmtDate(q.createdAt)}</td>
                <td><code>{fmtTimeMs(q.createdAt)}</code></td>
                <td>{q.bus ? `${q.bus.sideNumber} — ${q.bus.name}` : '—'}</td>
                <td>{STATUS_LABEL[q.status] ?? q.status}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p className="empty">ታሪክ የለም። ቲኬትዎ ከፍጠራ በኋላ 1 ሰዓት ውስጥ እዚህ ይታያል።</p>}
    </section>
    <footer>ለልማት ጥቅም ላይ የሚውል ስርዓት።</footer>
  </main>;
}
