import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import {
  expectNoAxeViolation,
  fakeApi,
  fakeManager,
  me,
  nationalMe,
  renderApp,
} from '../test/harness';

const text = 'Environnement de recette : données fictives uniquement';
const api = (user: ReturnType<typeof me>) => fakeApi({ 'GET /me': { body: user } });

describe('environment banner', () => {
  it('is shown in the application shell, accessibly', async () => {
    renderApp('/', api(nationalMe), fakeManager(), text);

    expect(await screen.findByRole('heading', { level: 1 })).toBeDefined();
    const note = screen.getByRole('note');
    expect(note.textContent).toBe(text);
    expect(screen.getByRole('main').contains(note)).toBe(true);
    expect(note.hasAttribute('tabindex')).toBe(false);
    await expectNoAxeViolation();
  });

  it('is also shown on the screens outside the shell', async () => {
    renderApp('/', api(me('reader')), fakeManager(), text);

    expect(await screen.findByRole('alert')).toBeDefined();
    expect(screen.getByRole('main').contains(screen.getByRole('note'))).toBe(true);
    await expectNoAxeViolation();
  });

  it('is absent by default', async () => {
    renderApp('/', api(nationalMe));

    expect(await screen.findByRole('heading', { level: 1 })).toBeDefined();
    expect(screen.queryByRole('note')).toBeNull();
  });
});
