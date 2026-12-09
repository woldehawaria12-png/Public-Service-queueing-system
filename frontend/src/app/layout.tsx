import type { Metadata } from 'next';
import './globals.css';

export const metadata: Metadata = {
  title: 'የአውቶቡስ ወረፋ እና ቲኬት ስርዓት',
  description: 'የተሳፋሪ ምዝገባ፣ የአውቶቡስ ወረፋዎች እና የቲኬት አስተዳደር'
};

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return <html lang="am"><body>{children}</body></html>;
}
