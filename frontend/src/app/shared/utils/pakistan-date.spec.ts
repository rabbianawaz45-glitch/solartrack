import { pakistanToday } from './pakistan-date';

describe('pakistanToday', () => {
  beforeEach(() => jasmine.clock().install());
  afterEach(() => jasmine.clock().uninstall());

  it('uses the Pakistan calendar date instead of the UTC date', () => {
    jasmine.clock().mockDate(new Date('2026-12-25T20:30:00Z'));
    expect(pakistanToday()).toBe('2026-12-26');
  });
});
