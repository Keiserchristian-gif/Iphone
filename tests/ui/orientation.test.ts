import { expect, it } from 'vitest';
import { isPortrait } from '../../src/ui/orientation';

it('detects portrait', () => expect(isPortrait(440, 956)).toBe(true));
it('detects landscape', () => expect(isPortrait(956, 440)).toBe(false));
