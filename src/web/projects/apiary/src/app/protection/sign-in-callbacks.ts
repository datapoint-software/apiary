import { ProtectionView } from '../api/models';

/** The redirect URI a route that asks visitors to sign in first uses at the identity provider. */
export function signInCallback(host: string): string {
  return `https://${host}/.apiary/sign-in/callback`;
}

/** Every redirect URI the identity provider needs for routes that ask visitors to sign in first, once per hostname. */
export function signInCallbacks(view: ProtectionView | undefined): readonly string[] {
  const hosts = new Set((view?.routes ?? []).filter((r) => r.extras.includes('signIn')).map((r) => r.host));
  return [...hosts].sort((a, b) => a.localeCompare(b)).map(signInCallback);
}
