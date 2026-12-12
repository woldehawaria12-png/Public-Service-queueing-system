'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect, useState } from 'react';
import AppShell from '@/components/AppShell';

type TrackResult = {
  complaintNumber: string; subject: string; status: string; category: string;
  bus: { sideNumber: string; name: string; route: string } | null;
  createdAt: string; resolution: string | null;
  history: { toStatus: string; createdAt: string; note: string | null }[];
};
type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string; photoUrl?: string | null }; token: string };

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const AUTH_KEY = 'busqueue_auth';

const STATUS_LABEL: Record<string, string> = {
  SUBMITTED: 'ቀርቧል', UNDER_REVIEW: 'በግምገማ ላይ', ACCEPTED: 'ተቀብሏል', REJECTED: 'ውድቅ ተደርጓል',
  ASSIGNED: 'ተመድቧል', UNDER_INVESTIGATION: 'በምርመራ ላይ', AWAITING_DRIVER_RESPONSE: 'የሾፌር መልስ በመጠባበቅ ላይ',
  AWAITING_PASSENGER_INFORMATION: 'ተጨማሪ መረጃ በመጠባበቅ ላይ', INVESTIGATION_COMPLETED: 'ምርመራ ተጠናቋል',
  RETURNED_FOR_REVISION: 'ለማስተካከያ ተመልሷል', ESCALATED: 'ከፍ ብሏል', RESOLVED: 'ተፈትሯል',
  CLOSED: 'ተዘግቷል', REOPENED: 'እንደገና ተከፍቷል'
};

export default function TrackComplaintPage() {
  const [session, setSession] = useState<Session | null>(null);
  const [reference, setReference] = useState('');
  const [pin, setPin] = useState('');
  const [result, setResult] = useState<TrackResult | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);
  const router = useRouter();

  useEffect(() => {
    try {
      const raw = localStorage.getItem(AUTH_KEY);
      if (!raw) { router.replace('/login'); return; }
      setSession(JSON.parse(raw) as Session);
    } catch { router.replace('/login'); }
  }, [router]);

  async function track(e: React.FormEvent) {
    e.preventDefault();
    setError(''); setResult(null); setLoading(true);
    try {
      const res = await fetch(`${API}/complaints/track/${encodeURIComponent(reference.trim())}?pin=${encodeURIComponent(pin.trim())}`);
      const data = await res.json();
      if (!res.ok) throw new Error(data.message || 'አቤቱታ አልተገኘም።');
      setResult(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'አቤቱታ አልተገኘም።');
    } finally { setLoading(false); }
  }

  function logout() {
    localStorage.removeItem(AUTH_KEY);
    router.replace('/login');
  }

  if (!session) return null;

  return (
    <AppShell user={session.user} onLogout={logout}>
      <div className="section-heading">
        <div>
          <h1 style={{ margin: 0 }}>አቤቱታ ይከታተሉ</h1>
          <p className="muted" style={{ margin: '4px 0 0' }}>የአቤቱታ ቁጥር እና PIN በመጠቀም ሁኔታውን ይመልከቱ</p>
        </div>
        <Link href="/complaints"><button type="button" className="light">← ተመለስ</button></Link>
      </div>

      <div className="panel" style={{ maxWidth: 560 }}>
        <form onSubmit={track}>
          {error && <p className="auth-error">{error}</p>}
          <label>የአቤቱታ ቁጥር ወይም ID<input required value={reference} onChange={e => setReference(e.target.value)} placeholder="CMP-20261212-0001" /></label>
          <label>PIN<input required value={pin} onChange={e => setPin(e.target.value)} placeholder="6 አሃዞች" maxLength={6} inputMode="numeric" /></label>
          <button type="submit" disabled={loading || !reference || pin.length < 4} style={{ width: '100%', marginTop: 8 }}>
            {loading ? 'በመፈለግ ላይ…' : 'ፈልግ'}
          </button>
        </form>
      </div>

      {result && (
        <div className="panel" style={{ maxWidth: 720, marginTop: 18 }}>
          <div className="section-heading">
            <h2 style={{ margin: 0 }}>{result.complaintNumber}</h2>
            <span className="queue-card-status status-waiting">{STATUS_LABEL[result.status] ?? result.status}</span>
          </div>
          <p><b>{result.subject}</b></p>
          <p className="muted">ምድብ: {result.category}{result.bus ? ` · አውቶቡስ: ${result.bus.sideNumber} ${result.bus.name}` : ''}</p>
          {result.resolution && (
            <div style={{ background: '#ecfdf5', border: '1px solid #abefc6', borderRadius: 10, padding: 12, margin: '10px 0' }}>
              <b>መፍትሄ:</b> {result.resolution}
            </div>
          )}
          <h3 style={{ marginTop: 16 }}>የሁኔታ ታሪክ</h3>
          <ul className="queue-list">
            {result.history.map((h, i) => (
              <li key={i} style={{ gridTemplateColumns: '1fr auto' }}>
                <div>
                  <b>{STATUS_LABEL[h.toStatus] ?? h.toStatus}</b>
                  {h.note && <div className="muted" style={{ fontSize: 12 }}>{h.note}</div>}
                </div>
                <small>{new Date(h.createdAt).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })}</small>
              </li>
            ))}
          </ul>
        </div>
      )}
    </AppShell>
  );
}
