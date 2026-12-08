import type { Metadata } from 'next';
import './globals.css';

export const metadata: Metadata = {
  title: 'Bus Queue & Ticketing System',
  description: 'Passenger registration, bus queues and ticket management'
};

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return <html lang="en"><body>{children}</body></html>;
}
