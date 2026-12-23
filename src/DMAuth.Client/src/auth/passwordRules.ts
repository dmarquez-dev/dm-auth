import { z } from 'zod'

// These match what .NET's char.IsDigit, and char.IsPunctuation or char.IsSymbol, accept in the
// API's PasswordPolicy.
const DIGIT = /\p{Nd}/u
const SPECIAL_CHARACTER = /[\p{P}\p{S}]/u

// Tested one UTF-16 unit at a time, as PasswordPolicy does, so neither half of a surrogate
// pair (an emoji) counts as a special character.
const hasCharacter = (password: string, pattern: RegExp): boolean =>
  password.split('').some(unit => pattern.test(unit))

/** The rules a new password must meet, with messages that start with `label`. */
export function newPasswordSchema(label: string) {
  return z
    .string()
    .min(8, `${label} must be at least 8 characters`)
    .superRefine((password, context) => {
      const missing: string[] = []
      if (!hasCharacter(password, DIGIT)) missing.push('one digit')
      if (!hasCharacter(password, SPECIAL_CHARACTER)) missing.push('one special character')
      if (missing.length > 0) {
        context.addIssue({ code: 'custom', message: `${label} must contain at least ${missing.join(' and ')}` })
      }
    })
}
