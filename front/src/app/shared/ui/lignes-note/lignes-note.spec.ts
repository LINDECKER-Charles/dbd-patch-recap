import { changeLine } from '../../../../testing/fixtures';
import { render, textOf } from '../../../../testing/test-providers';
import { NoteLines } from './lignes-note';

describe('NoteLines', () => {
  it('garde les lignes d’origine dans l’ordre, en anglais, sans la ligne-titre répétée', async () => {
    const fixture = await render(NoteLines, {
      lines: [
        changeLine({ text: 'Sprint Burst:', heading: true }),
        changeLine({ text: 'Exhausted:', status: 'context', heading: true, depth: 1 }),
        changeLine({ text: 'Increased to 60 seconds.', depth: 2 }),
      ],
      title: 'Sprint Burst',
    });
    const root = fixture.nativeElement as HTMLElement;
    const notes = [...root.querySelectorAll<HTMLElement>('.app-note')];

    expect(root.classList).toContain('app-notes');
    expect(root.getAttribute('lang')).toBe('en');
    expect(notes.map((note) => textOf(note))).toEqual(['Exhausted:', 'Increased to 60 seconds.']);
    expect(notes[0].classList).toContain('app-note--contexte');
    expect(notes[0].classList).toContain('app-note--titre');
    expect(notes[1].style.getPropertyValue('--app-profondeur')).toBe('2');
    expect(root.querySelector('.app-differe')).toBeNull();
  });

  it('étiquette une suite de notes de développeur une seule fois, dans la langue de l’interface', async () => {
    const fixture = await render(
      NoteLines,
      {
        lines: [
          changeLine({ text: 'We felt it was too strong.', devNote: true }),
          changeLine({ text: 'We will monitor it.', devNote: true }),
        ],
        deferred: true,
      },
      'en',
    );
    const root = fixture.nativeElement as HTMLElement;
    const labels = [...root.querySelectorAll('.app-note__etiquette')];

    expect(labels.map((label) => textOf(label))).toEqual(['Developer note']);
    expect(labels[0].getAttribute('lang')).toBe('en');
    expect(textOf(root.querySelector('.app-differe'))).toBe('Announced for a later version');
  });
});
