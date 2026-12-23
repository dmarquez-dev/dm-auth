import { describe, it, expect, vi, beforeEach } from 'vitest'
import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { RegisterPage } from './RegisterPage'
import { renderWithProviders } from '../test/renderWithProviders'
import { authApi } from '../api/authApi'

vi.mock('../api/authApi', () => ({
  authApi: {
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    me: vi.fn(() => new Promise(() => {})),
  },
}))

const setup = () =>
  renderWithProviders(
    <Routes>
      <Route path="/register" element={<RegisterPage />} />
      <Route path="/login" element={<p>Login page</p>} />
    </Routes>,
    { initialEntries: ['/register'], user: null }
  )

const fillValidForm = async (user: ReturnType<typeof userEvent.setup>, password = 'Secure1!') => {
  await user.type(screen.getByLabelText(/^email$/i), 'alice@test.com')
  await user.type(screen.getByLabelText(/^username$/i), 'alice')
  await user.type(screen.getByLabelText(/^display name$/i), 'Alice')
  await user.type(screen.getByLabelText(/^password$/i), password)
  await user.type(screen.getByLabelText(/confirm password/i), password)
}

const axiosErrorWith = (status: number, data: unknown) =>
  Object.assign(new Error('Request failed'), { isAxiosError: true, response: { status, data } })

const FIELD_LABELS = ['Email', 'Username', 'Display name', 'Password', 'Confirm password']

// A field's error is rendered between its own input and the next one.
const expectErrorUnder = (label: string, message: string) => {
  const input = screen.getByLabelText(label)
  const nextInput = screen.getByLabelText(FIELD_LABELS[FIELD_LABELS.indexOf(label) + 1])
  const error = screen.getByText(message)
  expect(input.compareDocumentPosition(error)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
  expect(nextInput.compareDocumentPosition(error)).toBe(Node.DOCUMENT_POSITION_PRECEDING)
}

describe('RegisterPage', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('renders all form fields and the submit button', () => {
    setup()
    expect(screen.getByLabelText(/^email$/i)).toBeInTheDocument()
    expect(screen.getByLabelText(/^username$/i)).toBeInTheDocument()
    expect(screen.getByLabelText(/^display name$/i)).toBeInTheDocument()
    expect(screen.getByLabelText(/^password$/i)).toBeInTheDocument()
    expect(screen.getByLabelText(/confirm password/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /create account/i })).toBeInTheDocument()
  })

  it('shows "Email is required" when submitted with an empty email', async () => {
    const user = userEvent.setup()
    setup()
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Email is required')).toBeVisible()
  })

  it('shows "Enter a valid email" for a malformed email', async () => {
    const user = userEvent.setup()
    setup()
    await user.type(screen.getByLabelText(/^email$/i), 'notanemail')
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Enter a valid email')).toBeVisible()
  })

  it('shows a min-length error for a short password', async () => {
    const user = userEvent.setup()
    setup()
    await user.type(screen.getByLabelText(/^password$/i), 'short')
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Password must be at least 8 characters')).toBeVisible()
  })

  it('shows "Passwords do not match" when confirm password differs', async () => {
    const user = userEvent.setup()
    setup()
    await user.type(screen.getByLabelText(/^email$/i), 'alice@test.com')
    await user.type(screen.getByLabelText(/^username$/i), 'alice')
    await user.type(screen.getByLabelText(/^display name$/i), 'Alice')
    await user.type(screen.getByLabelText(/^password$/i), 'Secure1!')
    await user.type(screen.getByLabelText(/confirm password/i), 'Different1!')
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Passwords do not match')).toBeVisible()
  })

  it('calls authApi.register with the correct payload on a valid submit', async () => {
    const user = userEvent.setup()
    vi.mocked(authApi.register).mockResolvedValueOnce({ data: { userId: 'u1' } } as never)
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(authApi.register).toHaveBeenCalledWith({
      email: 'alice@test.com',
      username: 'alice',
      displayName: 'Alice',
      password: 'Secure1!',
    })
  })

  it('navigates to /login?registered=1 after a successful registration', async () => {
    const user = userEvent.setup()
    vi.mocked(authApi.register).mockResolvedValueOnce({ data: { userId: 'u1' } } as never)
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Login page')).toBeVisible()
  })

  it.each([
    'An account with this email address already exists.',
    'An account with this username already exists.',
  ])('shows the 409 message "%s" in the alert and nowhere else', async (message) => {
    const user = userEvent.setup()
    vi.mocked(authApi.register).mockRejectedValueOnce(axiosErrorWith(409, { message }))
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    const alert = await screen.findByRole('alert')
    expect(alert.textContent).toBe(message)
    expect(screen.getAllByText(/already exists/i)).toEqual([alert])
  })

  it('shows the first API error of every named field under that field, and no alert', async () => {
    const user = userEvent.setup()
    vi.mocked(authApi.register).mockRejectedValueOnce(axiosErrorWith(400, {
      message: 'One or more validation errors occurred.',
      errors: {
        Email: ['Email refused.', 'Second email error.'],
        Username: ['Username refused.', 'Second username error.'],
        DisplayName: ['Display name refused.', 'Second display name error.'],
        Password: ['Password refused.', 'Second password error.'],
      },
    }))
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Password refused.')).toBeVisible()
    expectErrorUnder('Email', 'Email refused.')
    expectErrorUnder('Username', 'Username refused.')
    expectErrorUnder('Display name', 'Display name refused.')
    expectErrorUnder('Password', 'Password refused.')
    expect(screen.queryByText(/^Second/)).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each([
    { apiField: 'Email', label: 'Email' },
    { apiField: 'Username', label: 'Username' },
    { apiField: 'DisplayName', label: 'Display name' },
    { apiField: 'Password', label: 'Password' },
  ])('shows a lone $apiField error under its field, and no alert beside an unknown one', async ({ apiField, label }) => {
    const user = userEvent.setup()
    vi.mocked(authApi.register).mockRejectedValueOnce(axiosErrorWith(400, {
      message: 'One or more validation errors occurred.',
      errors: { [apiField]: ['Value refused.'], Unknown: ['Unknown refused.'] },
    }))
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Value refused.')).toBeVisible()
    expectErrorUnder(label, 'Value refused.')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each([
    {
      failure: 'a 400 with only a message',
      status: 400,
      data: { message: 'Password must contain at least one digit.' },
      shown: 'Password must contain at least one digit.',
    },
    {
      failure: 'a 400 whose errors name no field of the form',
      status: 400,
      data: { message: 'One or more validation errors occurred.', errors: { Unknown: ['Unknown refused.'] } },
      shown: 'One or more validation errors occurred.',
    },
    {
      failure: 'a 500 with a message',
      status: 500,
      data: { message: 'An unexpected error occurred.' },
      shown: 'An unexpected error occurred.',
    },
    {
      failure: 'a 429 with an empty body',
      status: 429,
      data: '',
      shown: 'Something went wrong. Please try again.',
    },
  ])('shows $shown in the alert for $failure', async ({ status, data, shown }) => {
    const user = userEvent.setup()
    vi.mocked(authApi.register).mockRejectedValueOnce(axiosErrorWith(status, data))
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect((await screen.findByRole('alert')).textContent).toBe(shown)
  })

  it.each([
    { password: 'Secure!!', message: 'Password must contain at least one digit' },
    { password: 'Secure11', message: 'Password must contain at least one special character' },
    { password: 'Secure 11', message: 'Password must contain at least one special character' },
    { password: 'SecurePw', message: 'Password must contain at least one digit and one special character' },
    { password: 'Secur1!', message: 'Password must be at least 8 characters' },
  ])('shows $message under the password and sends nothing for $password', async ({ password, message }) => {
    const user = userEvent.setup()
    setup()
    await fillValidForm(user, password)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText(message)).toBeVisible()
    expectErrorUnder('Password', message)
    expect(authApi.register).not.toHaveBeenCalled()
  })

  it.each(['Secure1§', 'Secure1€'])('sends the password "%s", whose only special character is not ASCII', async (password) => {
    const user = userEvent.setup()
    vi.mocked(authApi.register).mockResolvedValueOnce({ data: { userId: 'u1' } } as never)
    setup()
    await fillValidForm(user, password)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Login page')).toBeVisible()
    expect(authApi.register).toHaveBeenCalledWith(expect.objectContaining({ password }))
  })

  it('shows a username validation error on a 400 response with Username detail', async () => {
    const user = userEvent.setup()
    const error = Object.assign(new Error('Bad Request'), {
      isAxiosError: true,
      response: {
        status: 400,
        data: { errors: { Username: ['Username is already taken.'] } },
      },
    })
    vi.mocked(authApi.register).mockRejectedValueOnce(error)
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Username is already taken.')).toBeVisible()
  })

  it('shows a generic error message on an unexpected failure', async () => {
    const user = userEvent.setup()
    vi.mocked(authApi.register).mockRejectedValueOnce(new Error('Network Error'))
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByText('Something went wrong. Please try again.')).toBeVisible()
  })

  it('shows the form error in an alert when the registration fails', async () => {
    const user = userEvent.setup()
    vi.mocked(authApi.register).mockRejectedValueOnce(new Error('Network Error'))
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /create account/i }))
    expect(await screen.findByRole('alert')).toHaveTextContent(/^Something went wrong\. Please try again\.$/)
  })
})
