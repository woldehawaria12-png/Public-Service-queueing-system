'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect, useState } from 'react';

type Bus = { id: string; name: string; sideNumber: string; route: string; capacity: number };
type Queue = { id: string; queueNumber: number; status: string; createdAt: string; passenger?: { fullName: string; organization: string }; bus?: Bus };
type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string }; token: string };
const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

export default function HomePage() {
  const [buses, setBuses] = useState<Bus[]>([]);
  const [busId, setBusId] = useState('');
  const [passengerId, setPassengerId] = useState('');
  const [session, setSession] = useState<Session | null>(null);
  const [queues, setQueues] = useState<Queue[]>([]);
  const [message, setMessage] = useState('');
  const [loading, setLoading] = useState(false);
  const router = useRouter();

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (raw) {
        const data = JSON.parse(raw) as Session;
        setSession(data);
        setPassengerId(data.user.id);
      }
    } catch { /* ignore corrupt session */ }
  }, []);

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
    try { const response = await fetch(`${API}/queues?busId=${encodeURIComponent(busId)}`); if (response.ok) setQueues(await response.json()); }
    catch { /* API may still be starting */ }
  }
  useEffect(() => { void loadBuses(); }, []);
  useEffect(() => { if (busId) void loadQueue(); }, [busId]);

  async function createQueue(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault(); setMessage(''); setLoading(true);
    try {
      const response = await fetch(`${API}/queues`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ busId, passengerId }) });
      const result = await response.json();
      if (!response.ok) throw new Error(result.message || 'Queue creation failed.');
      setMessage(`Queue created successfully. Your number is ${String(result.queueNumber).padStart(4, '0')}.`);
      await loadQueue();
    } catch (error) { setMessage(error instanceof Error ? error.message : 'Unexpected error.'); }
    finally { setLoading(false); }
  }

  return <main className="shell">
    <header><div className="brand">🚌 <span>Bus Queue & Ticketing</span></div>
      <div className="header-auth">
        {session ? <><span className="user-name">{session.user.fullName}</span><button className="link-btn" type="button" onClick={logout}>Sign out</button></> : <><Link href="/login">Sign in</Link><Link href="/register">Create account</Link></>}
      </div>
    </header>
    <section className="hero"><p className="eyebrow">PASSENGER QUEUE MANAGEMENT</p><h1>Join the queue.<br/><span>Travel with confidence.</span></h1><p>Starter frontend connected to the NestJS API. Backend rules enforce the 11-hour passenger restriction and 60-passenger bus limit.</p></section>
    <section className="grid">
      <form className="panel" onSubmit={createQueue}><h2>Create a queue</h2>
        {session ? <p className="muted">Joining as <strong>{session.user.fullName}</strong>{session.user.organization ? ` (${session.user.organization})` : ''}.</p> : <p className="muted">You are not signed in. <Link href="/login">Sign in</Link> or <Link href="/register">create an account</Link> to join a queue.</p>}
        {!session && <label>Passenger ID<input required value={passengerId} onChange={e => setPassengerId(e.target.value)} placeholder="Paste a passenger UUID" /></label>}
        <label>Bus<select required value={busId} onChange={e => setBusId(e.target.value)}><option value="">Select bus</option>{buses.map(bus => <option key={bus.id} value={bus.id}>{bus.sideNumber} — {bus.name} ({bus.route})</option>)}</select></label>
        <button disabled={loading || !busId || !passengerId}>{loading ? 'Creating…' : 'Create queue'}</button>
        {message && <p className="notice" role="status">{message}</p>}
      </form>
      <section className="panel"><div className="section-heading"><div><h2>Current bus queue</h2><p className="muted">Ordered by queue number</p></div><button className="light" type="button" onClick={loadQueue}>Refresh</button></div>
        {queues.length ? <ol className="queue-list">{queues.map(q => <li key={q.id}><b>{String(q.queueNumber).padStart(4, '0')}</b><span>{q.passenger?.fullName || 'Passenger'}</span><small>{q.status}</small></li>)}</ol> : <p className="empty">No queue entries yet. Add a bus and passenger to begin.</p>}
      </section>
    </section>
    <footer>For development use. Authentication, admin screens and deployment configuration are the next implementation steps.</footer>
  </main>;
}
