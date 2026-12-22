import { TestBed } from '@angular/core/testing';
import { Confirmer, Toaster, provideErrorMessages } from '@datapoint/apiary-ui';
import { ProtectionLevel } from '../api/models';
import { appMessages } from '../errors/app-messages';
import { AcceptingConfirmer } from '../testing/accepting-confirmer';
import { aProblem } from '../testing/builders';
import { RefusingConfirmer } from '../testing/refusing-confirmer';
import { LevelChange } from './level-change';

function setUp(confirmer: AcceptingConfirmer | RefusingConfirmer = new AcceptingConfirmer()) {
  TestBed.configureTestingModule({ providers: [provideErrorMessages(appMessages), { provide: Confirmer, useValue: confirmer }] });
  const sent: (ProtectionLevel | null)[] = [];
  const send = async (level: ProtectionLevel | null): Promise<void> => void sent.push(level);
  return { change: TestBed.inject(LevelChange), toaster: TestBed.inject(Toaster), sent, send };
}

async function refuse(): Promise<void> {
  throw aProblem(503, 'cluster.upgrading');
}

describe('LevelChange', () => {
  it('applies a level and offers to undo it', async () => {
    const { change, toaster, sent, send } = setUp();

    const applied = await change.apply({ label: 'Shop', before: 'standard', next: 'strict', send });
    toaster.toasts()[0].action?.run();

    expect(applied).toBe(true);
    expect(toaster.toasts()[0].text).toContain('Shop is now Strict.');
    expect(sent).toEqual(['strict', 'standard']);
  });

  it('says when something follows the level above again', async () => {
    const { change, toaster, send } = setUp();

    await change.apply({ label: 'Shop', before: 'strict', next: null, send });

    expect(toaster.toasts()[0].text).toContain('Shop follows the level above it again.');
  });

  it('reports a refused change', async () => {
    const { change, toaster } = setUp();

    const applied = await change.apply({ label: 'Shop', before: null, next: 'basic', send: refuse });

    expect(applied).toBe(false);
    expect(toaster.toasts()[0].tone).toBe('error');
  });

  it('asks before turning protection off', async () => {
    const confirmer = new AcceptingConfirmer();
    const { change, sent, send } = setUp(confirmer);

    const applied = await change.apply({ label: 'Shop', before: null, next: 'off', send });

    expect(applied).toBe(true);
    expect(confirmer.asked[0].heading).toBe('Turn protection off for Shop?');
    expect(sent).toEqual(['off']);
  });

  it('leaves protection on when the answer is no', async () => {
    const { change, toaster, sent, send } = setUp(new RefusingConfirmer());

    const applied = await change.apply({ label: 'Shop', before: null, next: 'off', send });

    expect(applied).toBe(false);
    expect([sent, toaster.toasts()]).toEqual([[], []]);
  });

  it('reports an undo that fails', async () => {
    const { change, toaster } = setUp();
    const send = (level: ProtectionLevel | null): Promise<void> => (level === 'strict' ? Promise.resolve() : refuse());

    await change.apply({ label: 'Shop', before: 'basic', next: 'strict', send });
    toaster.toasts()[0].action?.run();

    await vi.waitFor(() => expect(toaster.toasts()[1]?.tone).toBe('error'));
  });
});
