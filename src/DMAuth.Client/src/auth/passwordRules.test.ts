import { describe, it, expect } from 'vitest'
import { newPasswordSchema } from './passwordRules'

const firstError = (password: string) =>
  newPasswordSchema('Password').safeParse(password).error?.issues[0].message

describe('newPasswordSchema', () => {
  it.each([
    { character: '!', kind: 'ASCII punctuation' },
    { character: '+', kind: 'an ASCII symbol' },
    { character: '_', kind: 'connector punctuation' },
    { character: '§', kind: 'non-ASCII punctuation' },
    { character: '€', kind: 'a currency symbol' },
    { character: '´', kind: 'a modifier symbol' },
    { character: '°', kind: 'another symbol' },
  ])('accepts $kind ($character) as the special character', ({ character }) => {
    expect(firstError(`Secure1${character}`)).toBeUndefined()
  })

  it.each(['1', '٣', '９'])('accepts the decimal digit %s', (digit) => {
    expect(firstError(`Secure!${digit}`)).toBeUndefined()
  })

  // PasswordPolicy reads UTF-16 units, so neither half of a surrogate pair counts there.
  it.each([
    { character: ' ', kind: 'a space' },
    { character: 'é', kind: 'a letter' },
    { character: '😀', kind: 'an emoji outside the BMP' },
  ])('does not count $kind as a special character', ({ character }) => {
    expect(firstError(`Secure1${character}`)).toBe('Password must contain at least one special character')
  })

  it.each(['²', 'Ⅷ', '𝟏'])('does not count %s as a digit', (character) => {
    expect(firstError(`Secure!${character}`)).toBe('Password must contain at least one digit')
  })

  it('names both rules when both are broken', () => {
    expect(firstError('SecurePw')).toBe('Password must contain at least one digit and one special character')
  })

  it('reports the length first and starts every message with the label', () => {
    expect(newPasswordSchema('New password').safeParse('short').error?.issues[0].message)
      .toBe('New password must be at least 8 characters')
  })
})
