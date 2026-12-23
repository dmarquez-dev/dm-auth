import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { act, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { ClientCreatePage } from './ClientCreatePage'
import { renderWithProviders } from '../test/renderWithProviders'
import { clientApi } from '../api/clientApi'
import type { User } from '../types/auth'

vi.mock('../api/clientApi', () => ({
  clientApi: {
    listClients: vi.fn(),
    getClient: vi.fn(),
    createClient: vi.fn(),
    updateClient: vi.fn(),
    deleteClient: vi.fn(),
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

const setup = () =>
  renderWithProviders(
    <Routes>
      <Route path="/clients/new" element={<ClientCreatePage />} />
      <Route path="/clients" element={<p>Clients page</p>} />
      <Route path="/clients/:id" element={<p>Client detail page</p>} />
    </Routes>,
    { initialEntries: ['/clients/new'], user: testUser }
  )

const fillValidForm = async (user: ReturnType<typeof userEvent.setup>) => {
  await user.type(screen.getByLabelText(/^name$/i), 'My App')
  await user.type(screen.getByPlaceholderText(/https:\/\/example.com\/callback/i), 'https://example.com/cb')
}

describe('ClientCreatePage — rendering', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('renders the name input', () => {
    setup()
    expect(screen.getByLabelText(/^name$/i)).toBeInTheDocument()
  })

  it('renders Public and Confidential client type radio buttons', () => {
    setup()
    expect(screen.getByRole('radio', { name: /public/i })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: /confidential/i })).toBeInTheDocument()
  })

  it('renders scope checkboxes for all available scopes', () => {
    setup()
    expect(screen.getByRole('checkbox', { name: /openid/i })).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: /profile/i })).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: /email/i })).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: /offline_access/i })).toBeInTheDocument()
  })

  it('renders the Register client and Cancel buttons', () => {
    setup()
    expect(screen.getByRole('button', { name: /register client/i })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /cancel/i })).toBeInTheDocument()
  })

  it('openid scope is pre-selected by default', () => {
    setup()
    expect(screen.getByRole('checkbox', { name: /openid/i })).toBeChecked()
  })

  it('Public is the default client type', () => {
    setup()
    expect(screen.getByRole('radio', { name: /public/i })).toBeChecked()
  })
})

describe('ClientCreatePage — validation', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('shows "Name is required" when submitted without a name', async () => {
    const user = userEvent.setup()
    setup()
    await user.click(screen.getByRole('button', { name: /register client/i }))
    expect(await screen.findByText('Name is required')).toBeVisible()
  })

  it('shows a URL validation error for a non-URL redirect URI', async () => {
    const user = userEvent.setup()
    setup()
    await user.type(screen.getByLabelText(/^name$/i), 'My App')
    await user.type(screen.getByPlaceholderText(/https:\/\/example.com\/callback/i), 'not-a-url')
    await user.click(screen.getByRole('button', { name: /register client/i }))
    expect(await screen.findByText(/must be a valid url/i)).toBeVisible()
  })

  it('shows "Select at least one scope" when all scopes are deselected', async () => {
    const user = userEvent.setup()
    setup()
    // openid is pre-checked — uncheck it
    await user.click(screen.getByRole('checkbox', { name: /openid/i }))
    await user.type(screen.getByLabelText(/^name$/i), 'My App')
    await user.type(screen.getByPlaceholderText(/https:\/\/example.com\/callback/i), 'https://example.com/cb')
    await user.click(screen.getByRole('button', { name: /register client/i }))
    expect(await screen.findByText(/select at least one scope/i)).toBeVisible()
  })
})

describe('ClientCreatePage — redirect URI field array', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('"+ Add redirect URI" appends a new input', async () => {
    const user = userEvent.setup()
    setup()
    const before = screen.getAllByPlaceholderText(/https:\/\/example.com\/callback/i).length
    await user.click(screen.getByRole('button', { name: /\+ add redirect uri/i }))
    expect(screen.getAllByPlaceholderText(/https:\/\/example.com\/callback/i)).toHaveLength(before + 1)
  })

  it('labels each redirect URI input with its position, including an added one', async () => {
    const user = userEvent.setup()
    setup()
    await user.type(screen.getByLabelText('Redirect URI 1'), 'https://example.com/one')
    await user.click(screen.getByRole('button', { name: '+ Add redirect URI' }))
    expect(screen.getByLabelText('Redirect URI 1')).toHaveValue('https://example.com/one')
    expect(screen.getByLabelText('Redirect URI 2')).toHaveValue('')
  })

  it('Remove button removes a URI field when there are multiple', async () => {
    const user = userEvent.setup()
    setup()
    await user.click(screen.getByRole('button', { name: /\+ add redirect uri/i }))
    const removeButtons = screen.getAllByRole('button', { name: /remove/i })
    expect(removeButtons.length).toBeGreaterThanOrEqual(1)
    await user.click(removeButtons[0])
    expect(screen.getAllByPlaceholderText(/https:\/\/example.com\/callback/i)).toHaveLength(1)
  })
})

describe('ClientCreatePage — API interaction', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('shows the SecretModal with the client ID after a successful Public client creation', async () => {
    const user = userEvent.setup()
    vi.mocked(clientApi.createClient).mockResolvedValueOnce({
      data: { clientId: 'c1', oAuthClientId: 'oauth-c1', clientSecret: null },
    } as never)
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /register client/i }))
    expect(await screen.findByText('Client registered')).toBeVisible()
    expect(await screen.findByText('oauth-c1')).toBeVisible()
    expect(screen.queryByText(/save your client secret/i)).not.toBeInTheDocument()
  })

  it('shows the client secret in the SecretModal for a Confidential client', async () => {
    const user = userEvent.setup()
    vi.mocked(clientApi.createClient).mockResolvedValueOnce({
      data: { clientId: 'c1', oAuthClientId: 'oauth-c1', clientSecret: 'super-secret-abc' },
    } as never)
    setup()
    await user.click(screen.getByRole('radio', { name: /confidential/i }))
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /register client/i }))
    expect(await screen.findByText(/save your client secret now/i)).toBeVisible()
    expect(await screen.findByText('super-secret-abc')).toBeVisible()
  })

  it('shows a root error message when the API call fails', async () => {
    const user = userEvent.setup()
    const error = Object.assign(new Error('Server error'), {
      isAxiosError: true,
      response: { status: 500, data: { message: 'Internal server error' } },
    })
    vi.mocked(clientApi.createClient).mockRejectedValueOnce(error)
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /register client/i }))
    expect(await screen.findByText('Internal server error')).toBeVisible()
    expect(screen.getByRole('alert')).toHaveTextContent('Internal server error')
  })

  it('Cancel navigates to /clients', async () => {
    const user = userEvent.setup()
    setup()
    await user.click(screen.getByRole('button', { name: /cancel/i }))
    expect(screen.getByText('Clients page')).toBeInTheDocument()
  })
})

describe('ClientCreatePage — scope toggling', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('toggles a scope on when checked', async () => {
    const user = userEvent.setup()
    setup()
    const emailCheckbox = screen.getByRole('checkbox', { name: /^email$/i })
    expect(emailCheckbox).not.toBeChecked()
    await user.click(emailCheckbox)
    expect(emailCheckbox).toBeChecked()
  })

  it('toggles openid off when unchecked', async () => {
    const user = userEvent.setup()
    setup()
    const openidCheckbox = screen.getByRole('checkbox', { name: /openid/i })
    expect(openidCheckbox).toBeChecked()
    await user.click(openidCheckbox)
    expect(openidCheckbox).not.toBeChecked()
  })
})

describe('ClientCreatePage — mutation pending state', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('shows "Registering…" while the create mutation is in flight', async () => {
    const user = userEvent.setup()
    vi.mocked(clientApi.createClient).mockReturnValue(new Promise(() => {}) as never)
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /register client/i }))
    expect(await screen.findByRole('button', { name: /registering/i })).toBeInTheDocument()
  })
})

describe('ClientCreatePage — API error edge cases', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('shows "Something went wrong." when the API throws a non-Axios error', async () => {
    const user = userEvent.setup()
    vi.mocked(clientApi.createClient).mockRejectedValueOnce(new Error('Network failure'))
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /register client/i }))
    expect(await screen.findByText('Something went wrong.')).toBeVisible()
  })

  it('shows "Failed to register client." when Axios error has no message body', async () => {
    const user = userEvent.setup()
    const error = Object.assign(new Error('Server Error'), {
      isAxiosError: true,
      response: { status: 500, data: {} },
    })
    vi.mocked(clientApi.createClient).mockRejectedValueOnce(error)
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /register client/i }))
    expect(await screen.findByText('Failed to register client.')).toBeVisible()
  })
})

describe('ClientCreatePage — SecretModal interactions', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    vi.spyOn(navigator.clipboard, 'writeText').mockResolvedValue(undefined)
  })
  afterEach(() => { vi.restoreAllMocks() })

  it('clicking Copy on the client ID calls clipboard.writeText and shows "Copied!"', async () => {
    const user = userEvent.setup()
    vi.mocked(clientApi.createClient).mockResolvedValueOnce({
      data: { clientId: 'c1', oAuthClientId: 'oauth-c1', clientSecret: null },
    } as never)
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /register client/i }))
    await screen.findByText('Client registered')

    await user.click(screen.getByRole('button', { name: /^copy$/i }))

    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('oauth-c1')
    expect(await screen.findByRole('button', { name: /copied!/i })).toBeInTheDocument()
  })

  it('clicking Copy on the client secret calls clipboard.writeText and shows "Copied!"', async () => {
    const user = userEvent.setup()
    vi.mocked(clientApi.createClient).mockResolvedValueOnce({
      data: { clientId: 'c1', oAuthClientId: 'oauth-c1', clientSecret: 'super-secret-abc' },
    } as never)
    setup()
    await user.click(screen.getByRole('radio', { name: /confidential/i }))
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /register client/i }))
    await screen.findByText('Client registered')

    // Two Copy buttons: [0] = client ID, [1] = client secret
    const copyButtons = screen.getAllByRole('button', { name: /^copy$/i })
    await user.click(copyButtons[1])

    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('super-secret-abc')
    expect(await screen.findByRole('button', { name: /copied!/i })).toBeInTheDocument()
  })

  it('clicking Done navigates to the client detail page', async () => {
    const user = userEvent.setup()
    vi.mocked(clientApi.createClient).mockResolvedValueOnce({
      data: { clientId: 'c1', oAuthClientId: 'oauth-c1', clientSecret: null },
    } as never)
    setup()
    await fillValidForm(user)
    await user.click(screen.getByRole('button', { name: /register client/i }))
    await screen.findByText('Client registered')

    await user.click(screen.getByRole('button', { name: /^done$/i }))

    expect(screen.getByText('Client detail page')).toBeInTheDocument()
  })
})

const COPY_FAILED = /^Could not copy\. Select the value and copy it by hand\.$/

const openDialog = async (user: ReturnType<typeof userEvent.setup>, clientSecret: string | null) => {
  vi.mocked(clientApi.createClient).mockResolvedValueOnce({
    data: { clientId: 'c1', oAuthClientId: 'oauth-c1', clientSecret },
  } as never)
  setup()
  await fillValidForm(user)
  await user.click(screen.getByRole('button', { name: /register client/i }))
  await screen.findByRole('heading', { name: 'Client registered' })
}

describe('ClientCreatePage — SecretModal copy result', () => {
  beforeEach(() => { vi.clearAllMocks() })
  afterEach(() => { vi.restoreAllMocks() })

  it('shows "Copied!" only once the clipboard write has resolved', async () => {
    const user = userEvent.setup()
    let resolveWrite = () => {}
    vi.spyOn(navigator.clipboard, 'writeText').mockReturnValueOnce(
      new Promise<void>(resolve => { resolveWrite = resolve })
    )
    await openDialog(user, null)

    await user.click(screen.getByRole('button', { name: 'Copy' }))
    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('oauth-c1')
    expect(screen.queryByRole('button', { name: 'Copied!' })).not.toBeInTheDocument()

    resolveWrite()
    expect(await screen.findByRole('button', { name: 'Copied!' })).toBeVisible()
  })

  it('shows an alert in the dialog, no "Copied!" and the full value when the clipboard write rejects', async () => {
    const user = userEvent.setup()
    vi.spyOn(navigator.clipboard, 'writeText').mockRejectedValueOnce(new Error('Write permission denied'))
    await openDialog(user, 'super-secret-abc')

    await user.click(screen.getAllByRole('button', { name: 'Copy' })[1])

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent(COPY_FAILED)
    expect(screen.getByRole('dialog')).toContainElement(alert)
    expect(screen.queryByRole('button', { name: 'Copied!' })).not.toBeInTheDocument()
    expect(screen.getByText('super-secret-abc')).toBeVisible()
  })

  it('shows the same alert and no "Copied!" when the browser has no clipboard', async () => {
    const user = userEvent.setup()
    await openDialog(user, 'super-secret-abc')
    // userEvent.setup() installs a clipboard stub, so it is removed only after that call.
    const clipboardStub = Object.getOwnPropertyDescriptor(navigator, 'clipboard')!
    Object.defineProperty(navigator, 'clipboard', { value: undefined, configurable: true })

    try {
      await user.click(screen.getAllByRole('button', { name: 'Copy' })[1])

      const alert = await screen.findByRole('alert')
      expect(alert).toHaveTextContent(COPY_FAILED)
      expect(screen.getByRole('dialog')).toContainElement(alert)
      expect(screen.queryByRole('button', { name: 'Copied!' })).not.toBeInTheDocument()
    } finally {
      Object.defineProperty(navigator, 'clipboard', clipboardStub)
    }
  })

  it('removes the alert when a later copy succeeds', async () => {
    const user = userEvent.setup()
    vi.spyOn(navigator.clipboard, 'writeText')
      .mockRejectedValueOnce(new Error('Write permission denied'))
      .mockResolvedValueOnce(undefined)
    await openDialog(user, null)

    await user.click(screen.getByRole('button', { name: 'Copy' }))
    expect(await screen.findByRole('alert')).toBeVisible()

    await user.click(screen.getByRole('button', { name: 'Copy' }))
    expect(await screen.findByRole('button', { name: 'Copied!' })).toBeVisible()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('removes the alert while a new copy is pending and shows it again when that copy fails too', async () => {
    const user = userEvent.setup()
    let rejectSecondWrite: (reason: Error) => void = () => {}
    vi.spyOn(navigator.clipboard, 'writeText')
      .mockRejectedValueOnce(new Error('Write permission denied'))
      .mockReturnValueOnce(new Promise<void>((_resolve, reject) => { rejectSecondWrite = reject }))
    await openDialog(user, null)

    await user.click(screen.getByRole('button', { name: 'Copy' }))
    expect(await screen.findByRole('alert')).toBeVisible()

    await user.click(screen.getByRole('button', { name: 'Copy' }))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    await act(async () => { rejectSecondWrite(new Error('Write permission denied')) })
    expect(screen.getByRole('alert')).toHaveTextContent(COPY_FAILED)
  })

  it('ignores the failure of an earlier copy that settles while a later one is pending', async () => {
    const user = userEvent.setup()
    let rejectFirstWrite: (reason: Error) => void = () => {}
    vi.spyOn(navigator.clipboard, 'writeText')
      .mockReturnValueOnce(new Promise<void>((_resolve, reject) => { rejectFirstWrite = reject }))
      .mockReturnValueOnce(new Promise<void>(() => {}))
    await openDialog(user, 'super-secret-abc')

    const [copyId, copySecret] = screen.getAllByRole('button', { name: 'Copy' })
    await user.click(copyId)
    await user.click(copySecret)
    await act(async () => { rejectFirstWrite(new Error('Write permission denied')) })

    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('removes an earlier "Copied!" when copying the other value fails', async () => {
    const user = userEvent.setup()
    vi.spyOn(navigator.clipboard, 'writeText')
      .mockResolvedValueOnce(undefined)
      .mockRejectedValueOnce(new Error('Write permission denied'))
    await openDialog(user, 'super-secret-abc')

    await user.click(screen.getAllByRole('button', { name: 'Copy' })[0])
    expect(await screen.findByRole('button', { name: 'Copied!' })).toBeVisible()

    // The first button now reads "Copied!", so the only "Copy" left is the secret's.
    await user.click(screen.getByRole('button', { name: 'Copy' }))
    expect(await screen.findByRole('alert')).toBeVisible()
    expect(screen.queryByRole('button', { name: 'Copied!' })).not.toBeInTheDocument()
  })

  it('ignores the failure of an earlier copy that settles after a later one succeeded', async () => {
    const user = userEvent.setup()
    let rejectFirstWrite: (reason: Error) => void = () => {}
    vi.spyOn(navigator.clipboard, 'writeText')
      .mockReturnValueOnce(new Promise<void>((_resolve, reject) => { rejectFirstWrite = reject }))
      .mockResolvedValueOnce(undefined)
    await openDialog(user, 'super-secret-abc')

    const [copyId, copySecret] = screen.getAllByRole('button', { name: 'Copy' })
    await user.click(copyId)
    await user.click(copySecret)
    expect(await screen.findByRole('button', { name: 'Copied!' })).toBe(copySecret)

    await act(async () => { rejectFirstWrite(new Error('Write permission denied')) })
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(copySecret).toHaveTextContent('Copied!')
  })
})

describe('ClientCreatePage — SecretModal keyboard and focus', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('is a modal dialog named by its heading and described by its paragraph', async () => {
    const user = userEvent.setup()
    await openDialog(user, 'super-secret-abc')

    const dialog = screen.getByRole('dialog')
    expect(dialog).toHaveAttribute('aria-modal', 'true')
    expect(dialog).toHaveAccessibleName('Client registered')
    expect(dialog).toHaveAccessibleDescription('Save your client secret now — it will not be shown again.')
  })

  it('puts focus on the dialog itself when it opens', async () => {
    const user = userEvent.setup()
    await openDialog(user, 'super-secret-abc')

    expect(screen.getByRole('dialog')).toHaveFocus()
  })

  it('stays open when Enter is pressed straight after it opens with a secret', async () => {
    const user = userEvent.setup()
    await openDialog(user, 'super-secret-abc')

    await user.keyboard('{Enter}')

    expect(screen.queryByText('Client detail page')).not.toBeInTheDocument()
    expect(screen.getByText('super-secret-abc')).toBeVisible()
  })

  describe.each([
    { shown: 'a secret', clientSecret: 'super-secret-abc', copyButtonCount: 2 },
    { shown: 'no secret', clientSecret: null, copyButtonCount: 1 },
  ])('with $shown', ({ clientSecret, copyButtonCount }) => {
    it('moves Tab through every button and from Done back to the first Copy', async () => {
      const user = userEvent.setup()
      await openDialog(user, clientSecret)
      const copyButtons = screen.getAllByRole('button', { name: 'Copy' })
      expect(copyButtons).toHaveLength(copyButtonCount)

      act(() => { copyButtons[0].focus() })
      for (const nextButton of [...copyButtons.slice(1), screen.getByRole('button', { name: 'Done' })]) {
        await user.tab()
        expect(nextButton).toHaveFocus()
      }

      await user.tab()
      expect(copyButtons[0]).toHaveFocus()
    })

    it('moves Shift+Tab from the first Copy to Done', async () => {
      const user = userEvent.setup()
      await openDialog(user, clientSecret)

      act(() => { screen.getAllByRole('button', { name: 'Copy' })[0].focus() })
      await user.tab({ shift: true })

      expect(screen.getByRole('button', { name: 'Done' })).toHaveFocus()
    })
  })

  it('moves Shift+Tab from the dialog itself to Done', async () => {
    const user = userEvent.setup()
    await openDialog(user, 'super-secret-abc')
    expect(screen.getByRole('dialog')).toHaveFocus()

    await user.tab({ shift: true })

    expect(screen.getByRole('button', { name: 'Done' })).toHaveFocus()
  })

  it('keeps focus inside when a value or the overlay is pressed', async () => {
    const user = userEvent.setup()
    await openDialog(user, 'super-secret-abc')
    const dialog = screen.getByRole('dialog')

    await user.click(screen.getByText('super-secret-abc'))
    expect(dialog).toContainElement(document.activeElement as HTMLElement)

    await user.click(screen.getByTestId('dialog-overlay'))
    expect(dialog).toContainElement(document.activeElement as HTMLElement)
  })

  it('opens the client detail page on Escape when no secret is shown', async () => {
    const user = userEvent.setup()
    await openDialog(user, null)

    await user.keyboard('{Escape}')

    expect(screen.getByText('Client detail page')).toBeInTheDocument()
  })

  it('stays open on Escape while a secret is shown', async () => {
    const user = userEvent.setup()
    await openDialog(user, 'super-secret-abc')

    await user.keyboard('{Escape}')

    expect(screen.getByRole('heading', { name: 'Client registered' })).toBeVisible()
    expect(screen.getByText('super-secret-abc')).toBeVisible()
  })
})
