import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ProfilePage } from './ProfilePage'
import { renderWithProviders } from '../test/renderWithProviders'
import { userApi } from '../api/userApi'
import type { User } from '../types/auth'

vi.mock('../api/userApi', () => ({
  userApi: {
    getProfile: vi.fn(),
    updateProfile: vi.fn(),
    changePassword: vi.fn(),
    deleteAccount: vi.fn(),
  },
}))

vi.mock('../api/authApi', () => ({
  authApi: {
    me: vi.fn(() => new Promise(() => {})),
    login: vi.fn(),
    logout: vi.fn(),
    register: vi.fn(),
  },
}))

const testUser: User = {
  userId: 'u1',
  username: 'alice',
  email: 'alice@test.com',
  displayName: 'Alice',
  emailVerified: true,
}

const setup = (user: User = testUser) =>
  renderWithProviders(<ProfilePage />, { user })

describe('ProfilePage — account info', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('displays the username', () => {
    setup()
    expect(screen.getByText(testUser.username)).toBeInTheDocument()
  })

  it('displays the email', () => {
    setup()
    expect(screen.getByText(testUser.email)).toBeInTheDocument()
  })

  it('shows "Verified" badge when email is verified', () => {
    setup()
    expect(screen.getByText('Verified')).toBeInTheDocument()
  })

  it('shows "Not verified" badge when email is not verified', () => {
    setup({ ...testUser, emailVerified: false })
    expect(screen.getByText('Not verified')).toBeInTheDocument()
  })

  it('pre-populates the display-name input with the current display name', () => {
    setup()
    expect(screen.getByDisplayValue(testUser.displayName)).toBeInTheDocument()
  })

  it('labels the display-name input', () => {
    setup()
    expect(screen.getByLabelText('Display name')).toHaveValue(testUser.displayName)
  })
})

describe('ProfilePage — update display name', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('shows "Display name updated." after a successful update', async () => {
    const user = userEvent.setup()
    vi.mocked(userApi.updateProfile).mockResolvedValueOnce({ data: { ...testUser, displayName: 'New Name' } } as never)
    setup()

    const input = screen.getByDisplayValue(testUser.displayName)
    await user.clear(input)
    await user.type(input, 'New Name')
    await user.click(screen.getByRole('button', { name: /^save$/i }))

    expect(await screen.findByText('Display name updated.')).toBeVisible()
    expect(userApi.updateProfile).toHaveBeenCalledWith({ displayName: 'New Name' })
  })

  it('shows a validation error when the display name is cleared', async () => {
    const user = userEvent.setup()
    setup()

    const input = screen.getByDisplayValue(testUser.displayName)
    await user.clear(input)
    await user.click(screen.getByRole('button', { name: /^save$/i }))

    expect(await screen.findByText('Display name is required')).toBeVisible()
  })

  it('shows the API message in an alert when the update is rejected', async () => {
    const user = userEvent.setup()
    const error = Object.assign(new Error('Bad Request'), {
      isAxiosError: true,
      response: { status: 400, data: { message: 'Display name is not allowed.' } },
    })
    vi.mocked(userApi.updateProfile).mockRejectedValueOnce(error)
    setup()

    await user.type(screen.getByDisplayValue(testUser.displayName), ' B')
    await user.click(screen.getByRole('button', { name: /^save$/i }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Display name is not allowed.')
  })
})

describe('ProfilePage — change password', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('shows "Password changed successfully." after a successful change', async () => {
    const user = userEvent.setup()
    vi.mocked(userApi.changePassword).mockResolvedValueOnce({ data: undefined } as never)
    setup()

    await user.type(screen.getByLabelText(/current password/i), 'OldPass1!')
    await user.type(screen.getByLabelText(/^new password$/i), 'NewPass1!')
    await user.type(screen.getByLabelText(/confirm new password/i), 'NewPass1!')
    await user.click(screen.getByRole('button', { name: /change password/i }))

    expect(await screen.findByText('Password changed successfully.')).toBeVisible()
    expect(userApi.changePassword).toHaveBeenCalledWith({
      currentPassword: 'OldPass1!',
      newPassword: 'NewPass1!',
    })
  })

  it('shows "Incorrect password." when the current password is wrong (401)', async () => {
    const user = userEvent.setup()
    const error = Object.assign(new Error('Unauthorized'), {
      isAxiosError: true,
      response: { status: 401 },
    })
    vi.mocked(userApi.changePassword).mockRejectedValueOnce(error)
    setup()

    await user.type(screen.getByLabelText(/current password/i), 'WrongPass1!')
    await user.type(screen.getByLabelText(/^new password$/i), 'NewPass1!')
    await user.type(screen.getByLabelText(/confirm new password/i), 'NewPass1!')
    await user.click(screen.getByRole('button', { name: /change password/i }))

    expect(await screen.findByText('Incorrect password.')).toBeVisible()
  })

  it('shows a generic error for non-401 failures', async () => {
    const user = userEvent.setup()
    vi.mocked(userApi.changePassword).mockRejectedValueOnce(new Error('Network error'))
    setup()

    await user.type(screen.getByLabelText(/current password/i), 'OldPass1!')
    await user.type(screen.getByLabelText(/^new password$/i), 'NewPass1!')
    await user.type(screen.getByLabelText(/confirm new password/i), 'NewPass1!')
    await user.click(screen.getByRole('button', { name: /change password/i }))

    expect(await screen.findByText('Failed to change password. Please try again.')).toBeVisible()
    expect(screen.getByRole('alert')).toHaveTextContent('Failed to change password. Please try again.')
  })

  it('shows a validation error when new passwords do not match', async () => {
    const user = userEvent.setup()
    setup()

    await user.type(screen.getByLabelText(/current password/i), 'OldPass1!')
    await user.type(screen.getByLabelText(/^new password$/i), 'NewPass1!')
    await user.type(screen.getByLabelText(/confirm new password/i), 'DifferentPass1!')
    await user.click(screen.getByRole('button', { name: /change password/i }))

    expect(await screen.findByText('Passwords do not match')).toBeVisible()
  })
})

// Replaces window.location with a plain object, so assigning href records the target
// instead of asking jsdom to navigate.
const stubLocation = () => {
  vi.stubGlobal('location', {
    origin: window.location.origin,
    pathname: '/profile',
    search: '',
    href: `${window.location.origin}/profile`,
  })
}

// Opens the Danger zone's confirmation form and returns queries scoped to that section,
// where "Current password" names the deletion form's input, not the change-password one.
const openDeleteForm = async (user: ReturnType<typeof userEvent.setup>) => {
  await user.click(screen.getByRole('button', { name: 'Delete account' }))
  return within(screen.getByRole('region', { name: 'Danger zone' }))
}

describe('ProfilePage — delete account', () => {
  beforeEach(() => { vi.clearAllMocks() })
  afterEach(() => { vi.unstubAllGlobals() })

  it('enables Delete my account only once the typed email matches exactly, in the same letter case, and a password is entered', async () => {
    const user = userEvent.setup()
    setup()
    const dangerZone = await openDeleteForm(user)
    const submit = dangerZone.getByRole('button', { name: 'Delete my account' })

    expect(submit).toBeDisabled()

    await user.type(dangerZone.getByLabelText('Current password'), 'Secret1!')
    expect(submit).toBeDisabled()

    const confirmEmail = dangerZone.getByLabelText('Type your email to confirm')
    await user.type(confirmEmail, 'ALICE@TEST.COM')
    expect(submit).toBeDisabled()

    await user.clear(confirmEmail)
    await user.type(confirmEmail, 'alice@test.com')
    expect(submit).toBeEnabled()
  })

  it.each([' alice@test.com', 'alice@test.com '])(
    'keeps Delete my account disabled when the typed email is %j, which differs only by a space',
    async (typedEmail) => {
      const user = userEvent.setup()
      setup()
      const dangerZone = await openDeleteForm(user)

      await user.type(dangerZone.getByLabelText('Current password'), 'Secret1!')
      await user.type(dangerZone.getByLabelText('Type your email to confirm'), typedEmail)

      expect(dangerZone.getByRole('button', { name: 'Delete my account' })).toBeDisabled()
    }
  )

  it('keeps Delete my account disabled when the email matches but no password is entered', async () => {
    const user = userEvent.setup()
    setup()
    const dangerZone = await openDeleteForm(user)

    await user.type(dangerZone.getByLabelText('Type your email to confirm'), 'alice@test.com')

    expect(dangerZone.getByRole('button', { name: 'Delete my account' })).toBeDisabled()
  })

  it('sends only the current password to userApi.deleteAccount when submitted', async () => {
    const user = userEvent.setup()
    stubLocation()
    vi.mocked(userApi.deleteAccount).mockResolvedValueOnce({ data: undefined } as never)
    setup()
    const dangerZone = await openDeleteForm(user)

    await user.type(dangerZone.getByLabelText('Current password'), 'Secret1!')
    await user.type(dangerZone.getByLabelText('Type your email to confirm'), 'alice@test.com')
    await user.click(dangerZone.getByRole('button', { name: 'Delete my account' }))

    await waitFor(() => expect(userApi.deleteAccount).toHaveBeenCalledTimes(1))
    expect(userApi.deleteAccount).toHaveBeenCalledWith({ currentPassword: 'Secret1!' })
  })

  it('disables Delete my account while the deletion request is in flight', async () => {
    const user = userEvent.setup()
    vi.mocked(userApi.deleteAccount).mockReturnValueOnce(new Promise(() => {}))
    setup()
    const dangerZone = await openDeleteForm(user)

    await user.type(dangerZone.getByLabelText('Current password'), 'Secret1!')
    await user.type(dangerZone.getByLabelText('Type your email to confirm'), 'alice@test.com')
    const submit = dangerZone.getByRole('button', { name: 'Delete my account' })
    expect(submit).toBeEnabled()
    await user.click(submit)

    await waitFor(() => expect(userApi.deleteAccount).toHaveBeenCalledTimes(1))
    expect(submit).toBeDisabled()
  })

  it('shows the API message in an alert and keeps the user on the page when deletion is rejected', async () => {
    const user = userEvent.setup()
    const error = Object.assign(new Error('Bad Request'), {
      isAxiosError: true,
      response: { status: 400, data: { message: 'Current password is incorrect.' } },
    })
    vi.mocked(userApi.deleteAccount).mockRejectedValueOnce(error)
    setup()
    const dangerZone = await openDeleteForm(user)

    await user.type(dangerZone.getByLabelText('Current password'), 'WrongPass1!')
    await user.type(dangerZone.getByLabelText('Type your email to confirm'), 'alice@test.com')
    await user.click(dangerZone.getByRole('button', { name: 'Delete my account' }))

    expect(await dangerZone.findByRole('alert')).toHaveTextContent('Current password is incorrect.')
    expect(screen.getByRole('heading', { name: 'Danger zone' })).toBeVisible()
  })

  it('shows "Failed to delete your account." in an alert when the rejection carries no message', async () => {
    const user = userEvent.setup()
    vi.mocked(userApi.deleteAccount).mockRejectedValueOnce(new Error('Network error'))
    setup()
    const dangerZone = await openDeleteForm(user)

    await user.type(dangerZone.getByLabelText('Current password'), 'Secret1!')
    await user.type(dangerZone.getByLabelText('Type your email to confirm'), 'alice@test.com')
    await user.click(dangerZone.getByRole('button', { name: 'Delete my account' }))

    expect(await dangerZone.findByRole('alert')).toHaveTextContent('Failed to delete your account.')
  })

  it('sends the browser to /login after a successful deletion', async () => {
    const user = userEvent.setup()
    stubLocation()
    vi.mocked(userApi.deleteAccount).mockResolvedValueOnce({ data: undefined } as never)
    setup()
    const dangerZone = await openDeleteForm(user)

    await user.type(dangerZone.getByLabelText('Current password'), 'Secret1!')
    await user.type(dangerZone.getByLabelText('Type your email to confirm'), 'alice@test.com')
    await user.click(dangerZone.getByRole('button', { name: 'Delete my account' }))

    await waitFor(() => expect(window.location.href).toBe('/login'))
  })
})
