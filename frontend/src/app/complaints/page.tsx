'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect, useState } from 'react';
import AppShell from '@/components/AppShell';

type Attachment = { id: string; fileUrl: string; fileName: string; fileType: string };
type Complaint = {
  id: string; complaintNumber: string; subject: string; status: string; createdAt: string;
  category?: { name: string }; bus?: { sideNumber: string; name: string } | null;
  attachments?: Attachment[];
};
type Summary = { total: number; submitted: number; underReview: number; underInvestigation: number; resolved: number; rejected: number; escalated: number };
type Session = { user: { id: string; fullName: string; phone: string; organization: string; role: string; photoUrl?: string | null }; token: string };

const API = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:4000/api';
const API_ORIGIN = API.replace(/\/api\/?$/, '');
const AUTH_KEY = 'busqueue_auth';

const STATUS_LABEL: Record<string, string> = {
  SUBMITTED: 'ቀርቧል', UNDER_REVIEW: 'በግምገማ ላይ', ACCEPTED: 'ተቀብሏል', REJECTED: 'ውድቅ ተደርጓል',
  ASSIGNED: 'ተመድቧል', UNDER_INVESTIGATION: 'በምርመራ ላይ', AWAITING_DRIVER_RESPONSE: 'የሾፌር መልስ በመጠባበቅ ላይ',
  AWAITING_PASSENGER_INFORMATION: 'ተጨማሪ መረጃ በመጠባበቅ ላይ', INVESTIGATION_COMPLETED: 'ምርመራ ተጠናቋል',
  RETURNED_FOR_REVISION: 'ለማስተካከያ ተመልሷል', ESCALATED: 'ከፍ ብሏል', RESOLVED: 'ተፈትሯል',
  CLOSED: 'ተዘግቷል', REOPENED: 'እንደገና ተከፍቷል'
};

function fmtDate(iso: string) {
  return new Date(iso).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
}

export default function ComplaintsPage() {
  const [session, setSession] = useState<Session | null>(null);
  const [complaints, setComplaints] = useState<Complaint[]>([]);
  const [summary, setSummary] = useState<Summary | null>(null);
  const [error, setError] = useState('');
  const [expanded, setExpanded] = useState<string | null>(null);
  const [uploading, setUploading] = useState('');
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
      const [cRes, sRes] = await Promise.all([
        fetch(`${API}/complaints/mine`, { headers: { Authorization: `Bearer ${token}` } }),
        fetch(`${API}/complaints/summary`, { headers: { Authorization: `Bearer ${token}` } })
      ]);
      if (cRes.ok) setComplaints(await cRes.json());
      if (sRes.ok) setSummary(await sRes.json());
    } catch { setError('ውሂብ መጫን አልተቻለም።'); }
  }

  async function uploadAttachment(complaintId: string, file: File) {
    if (!session) return;
    setUploading(complaintId); setError('');
    try {
      const fd = new FormData();
      fd.append('file', file);
      const res = await fetch(`${API}/complaints/${complaintId}/attachments`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${session.token}` },
        body: fd
      });
      const data = await res.json();
      if (!res.ok) throw new Error(data.message || 'ፋይል መስቀል አልተቻለም።');
      await load(session.token);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'ፋይል መስቀል አልተቻለም።');
    } finally { setUploading(''); }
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
          <h1 style={{ margin: 0 }}>አቤቱታዎቼ</h1>
          <p className="muted" style={{ margin: '4px 0 0' }}>የአውቶቡስ አገልግሎት ስለተከሰተልዎት ቅሬታ ያስገቡ እና ያከታተሉ</p>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <Link href="/complaints/track"><button type="button" className="light">ይከታተሉ</button></Link>
          <Link href="/complaints/new"><button type="button">+ አዲስ አቤቱታ</button></Link>
        </div>
      </div>

      {error && <p className="auth-error">{error}</p>}

      {summary && (
        <div className="grid" style={{ gridTemplateColumns: 'repeat(auto-fit,minmax(140px,1fr))', marginBottom: 18 }}>
          {[
            ['ጠቅላላ', summary.total], ['ቀርበዋል', summary.submitted], ['በግምገማ ላይ', summary.underReview],
            ['በምርመራ ላይ', summary.underInvestigation], ['ተፈትረዋል', summary.resolved], ['ውድቅ', summary.rejected]
          ].map(([label, value]) => (
            <div key={label as string} className="panel" style={{ padding: '14px 16px', textAlign: 'center' }}>
              <div style={{ fontSize: 26, fontWeight: 800, color: 'var(--blue)' }}>{value}</div>
              <div className="muted" style={{ margin: 0, fontSize: 12 }}>{label}</div>
            </div>
          ))}
        </div>
      )}

      <div className="panel">
        <h2>የእኔ አቤቱታዎች</h2>
        {complaints.length === 0 ? (
          <p className="empty">እስካሁን የቀረቡ አቤቱታዎች የሉም። <Link href="/complaints/new">አዲስ አቤቱታ ያስገቡ</Link></p>
        ) : (
          <table className="history-table">
            <thead>
              <tr><th>ቁጥር</th><th>ርዕስ</th><th>ምድብ</th><th>አውቶቡስ</th><th>ቀን</th><th>ሁኔታ</th></tr>
            </thead>
            <tbody>
              {complaints.map(c => (
                <>
                  <tr key={c.id} onClick={() => setExpanded(expanded === c.id ? null : c.id)} style={{ cursor: 'pointer' }}>
                    <td><b>{c.complaintNumber}</b></td>
                    <td>{c.subject}</td>
                    <td>{c.category?.name ?? '—'}</td>
                    <td>{c.bus ? `${c.bus.sideNumber} · ${c.bus.name}` : '—'}</td>
                    <td>{fmtDate(c.createdAt)}</td>
                    <td><span className={`queue-card-status status-${c.status === 'RESOLVED' || c.status === 'CLOSED' ? 'boarded' : c.status === 'REJECTED' ? 'cancelled' : 'waiting'}`}>{STATUS_LABEL[c.status] ?? c.status}</span></td>
                  </tr>
                  {expanded === c.id && (
                    <tr key={`${c.id}-detail`}>
                      <td colSpan={6} style={{ background: '#f8faff' }}>
                        <div style={{ padding: '8px 4px' }}>
                          <b>የደረሰ ፋይሎች:</b>
                          {(c.attachments ?? []).length === 0 ? <span className="muted"> የሉም</span> : (
                            <ul style={{ margin: '6px 0', paddingLeft: 18 }}>
                              {(c.attachments ?? []).map(a => (
                                <li key={a.id}><a href={a.fileUrl.startsWith('http') ? a.fileUrl : `${API_ORIGIN}${a.fileUrl}`} target="_blank" rel="noreferrer">📎 {a.fileName}</a></li>
                              ))}
                            </ul>
                          )}
                          <label style={{ fontWeight: 400, fontSize: 13 }}>
                            ፋይል ጨምር (ምስል/PDF, ከፍተኛው 10MB):
                            <input type="file" accept="image/*,.pdf" disabled={uploading === c.id} style={{ display: 'inline-block', width: 'auto', marginLeft: 8 }} onChange={e => { const f = e.target.files?.[0]; if (f) void uploadAttachment(c.id, f); e.target.value = ''; }} />
                          </label>
                        </div>
                      </td>
                    </tr>
                  )}
                </>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </AppShell>
  );
}
