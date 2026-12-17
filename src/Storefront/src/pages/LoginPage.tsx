import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import { Navigate, useLocation } from 'react-router';
import { api } from '../api';
import { setSession, useSession } from '../session';
import { ErrorMessage } from '../ui';

export function LoginPage() {
  const session = useSession();
  const from = (useLocation().state as { from?: string } | null)?.from ?? '/';
  const [isNew, setIsNew] = useState(false);

  const submit = useMutation({
    mutationFn: async ({ email, password }: { email: string; password: string }) => {
      if (isNew) await api.register(email, password);
      return api.login(email, password);
    },
    onSuccess: setSession,
  });

  if (session) return <Navigate to={from} replace />;

  return (
    <form
      className="panel login"
      onSubmit={(e) => {
        e.preventDefault();
        const form = new FormData(e.currentTarget);
        submit.mutate({ email: String(form.get('email')).trim(), password: String(form.get('password')) });
      }}
    >
      <h1>{isNew ? 'Create an account' : 'Log in'}</h1>
      <label>
        Email
        <input name="email" type="email" autoComplete="email" required maxLength={256} />
      </label>
      <label>
        Password
        <input
          name="password"
          type="password"
          autoComplete={isNew ? 'new-password' : 'current-password'}
          required
          minLength={isNew ? 10 : undefined}
          maxLength={100}
          aria-describedby={isNew ? 'password-hint' : undefined}
        />
        {isNew && (
          <span id="password-hint" className="muted">
            At least 10 characters
          </span>
        )}
      </label>
      <ErrorMessage error={submit.error} />
      <button className="button wide" disabled={submit.isPending}>
        {submit.isPending ? 'One moment…' : isNew ? 'Create account' : 'Log in'}
      </button>
      <button
        type="button"
        className="link"
        onClick={() => {
          submit.reset();
          setIsNew(!isNew);
        }}
      >
        {isNew ? 'I already have an account' : 'I am new here'}
      </button>
    </form>
  );
}
