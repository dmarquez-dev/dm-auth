import { useMemo, useRef, useState } from 'react'

import { useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { isAxiosError } from 'axios'
import { useAuth } from '../auth/useAuth'
import { userApi } from '../api/userApi'

const profileSchema = z.object({
  displayName: z
    .string()
    .min(1, 'Display name is required')
    .max(100, 'Display name must be 100 characters or fewer'),
})

const passwordSchema = z
  .object({
    currentPassword: z.string().min(1, 'Current password is required'),
    newPassword: z.string().min(8, 'New password must be at least 8 characters'),
    confirmPassword: z.string().min(1, 'Please confirm your new password'),
  })
  .refine(values => values.newPassword === values.confirmPassword, {
    message: 'Passwords do not match',
    path: ['confirmPassword'],
  })

// The typed email must equal the account email exactly (no case folding, no trimming).
// It is a client-side guard only: the request carries the current password alone.
const buildDeleteAccountSchema = (accountEmail: string) =>
  z
    .object({
      currentPassword: z.string().min(1, 'Current password is required'),
      confirmEmail: z.string(),
    })
    .refine(values => values.confirmEmail === accountEmail, {
      message: 'Type your email exactly as shown to confirm',
      path: ['confirmEmail'],
    })

type ProfileFormValues = z.infer<typeof profileSchema>
type PasswordFormValues = z.infer<typeof passwordSchema>
type DeleteAccountFormValues = z.infer<ReturnType<typeof buildDeleteAccountSchema>>

const DELETE_ACCOUNT_FALLBACK_ERROR = 'Failed to delete your account.'

function Field({
  label,
  value,
}: {
  label: string
  value: string
}) {
  return (
    <div>
      <p className="text-xs font-medium text-gray-500">{label}</p>
      <p className="mt-0.5 text-sm text-gray-900">{value}</p>
    </div>
  )
}

function DeleteAccountForm({
  accountEmail,
  onCancel,
}: {
  accountEmail: string
  onCancel: () => void
}) {
  const queryClient = useQueryClient()
  const schema = useMemo(() => buildDeleteAccountSchema(accountEmail), [accountEmail])

  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors, isSubmitting },
  } = useForm<DeleteAccountFormValues>({
    resolver: zodResolver(schema),
    defaultValues: { currentPassword: '', confirmEmail: '' },
  })

  const [currentPassword, confirmEmail] = useWatch({
    control,
    name: ['currentPassword', 'confirmEmail'],
  })

  const deleteAccount = useMutation({
    mutationFn: (values: DeleteAccountFormValues) =>
      userApi.deleteAccount({ currentPassword: values.currentPassword }),
    onSuccess: () => {
      queryClient.clear()
      window.location.href = '/login'
    },
    onError: (error) => {
      const message = isAxiosError(error)
        ? (error.response?.data?.message ?? DELETE_ACCOUNT_FALLBACK_ERROR)
        : DELETE_ACCOUNT_FALLBACK_ERROR
      setError('root', { message })
    },
  })

  const isBusy = isSubmitting || deleteAccount.isPending
  const canSubmit = confirmEmail === accountEmail && currentPassword !== '' && !isBusy

  return (
    <form
      onSubmit={handleSubmit(values => deleteAccount.mutate(values))}
      noValidate
      className="mt-4 flex flex-col gap-4"
    >
      <p className="text-sm text-gray-700">
        To confirm, enter your current password and type <span className="font-medium">{accountEmail}</span>.
      </p>

      <div>
        <label htmlFor="deleteCurrentPassword" className="mb-1 block text-sm font-medium text-gray-700">
          Current password
        </label>
        <input
          {...register('currentPassword')}
          id="deleteCurrentPassword"
          type="password"
          autoComplete="current-password"
          autoFocus
          className="w-full rounded-md border border-gray-300 px-3 py-2 text-sm text-gray-900 focus:border-red-500 focus:outline-none focus:ring-1 focus:ring-red-500"
        />
        {errors.currentPassword && (
          <p className="mt-1 text-xs text-red-600">{errors.currentPassword.message}</p>
        )}
      </div>

      <div>
        <label htmlFor="deleteConfirmEmail" className="mb-1 block text-sm font-medium text-gray-700">
          Type your email to confirm
        </label>
        <input
          {...register('confirmEmail')}
          id="deleteConfirmEmail"
          type="text"
          autoComplete="off"
          autoCapitalize="none"
          spellCheck={false}
          className="w-full rounded-md border border-gray-300 px-3 py-2 text-sm text-gray-900 focus:border-red-500 focus:outline-none focus:ring-1 focus:ring-red-500"
        />
        {errors.confirmEmail && (
          <p className="mt-1 text-xs text-red-600">{errors.confirmEmail.message}</p>
        )}
      </div>

      {errors.root && (
        <p role="alert" className="rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">
          {errors.root.message}
        </p>
      )}

      <div className="flex flex-wrap gap-3">
        <button
          type="submit"
          disabled={!canSubmit}
          className="rounded-md bg-red-600 px-4 py-2 text-sm font-medium text-white hover:bg-red-700 focus:outline-none focus:ring-2 focus:ring-red-500 focus:ring-offset-2 disabled:opacity-60 transition-colors"
        >
          Delete my account
        </button>
        <button
          type="button"
          onClick={onCancel}
          disabled={isBusy}
          className="rounded-md border border-gray-300 bg-white px-4 py-2 text-sm font-medium text-gray-700 hover:bg-gray-50 focus:outline-none focus:ring-2 focus:ring-indigo-500 disabled:opacity-60 transition-colors"
        >
          Cancel
        </button>
      </div>
    </form>
  )
}

function DangerZone({ accountEmail }: { accountEmail: string }) {
  const [isFormOpen, setIsFormOpen] = useState(false)
  const triggerRef = useRef<HTMLButtonElement>(null)

  const closeForm = () => {
    setIsFormOpen(false)
    triggerRef.current?.focus()
  }

  return (
    <section
      aria-labelledby="dangerZoneHeading"
      className="mt-8 rounded-xl border border-red-200 bg-white p-6"
    >
      <h2 id="dangerZoneHeading" className="mb-1 text-sm font-semibold text-red-700">
        Danger zone
      </h2>
      <p className="mb-4 text-sm text-gray-500">
        Deleting your account permanently removes it together with every client you own and their
        consents and tokens. It cannot be undone.
      </p>
      <button
        ref={triggerRef}
        type="button"
        aria-expanded={isFormOpen}
        onClick={() => setIsFormOpen(current => !current)}
        className="rounded-md border border-red-300 px-4 py-2 text-sm font-medium text-red-700 hover:bg-red-50 focus:outline-none focus:ring-2 focus:ring-red-500 transition-colors"
      >
        Delete account
      </button>
      {isFormOpen ? <DeleteAccountForm accountEmail={accountEmail} onCancel={closeForm} /> : null}
    </section>
  )
}

export function ProfilePage() {
  const { user } = useAuth()
  const queryClient = useQueryClient()

  const profileForm = useForm<ProfileFormValues>({
    resolver: zodResolver(profileSchema),
    values: { displayName: user?.displayName ?? '' },
  })

  const passwordForm = useForm<PasswordFormValues>({
    resolver: zodResolver(passwordSchema),
  })

  const updateProfile = useMutation({
    mutationFn: (values: ProfileFormValues) => userApi.updateProfile(values),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['auth', 'me'] })
      profileForm.reset(profileForm.getValues())
    },
    onError: (error) => {
      const message = isAxiosError(error)
        ? (error.response?.data?.message ?? 'Failed to update profile.')
        : 'Something went wrong.'
      profileForm.setError('root', { message })
    },
  })

  const changePassword = useMutation({
    mutationFn: (values: PasswordFormValues) =>
      userApi.changePassword({
        currentPassword: values.currentPassword,
        newPassword: values.newPassword,
      }),
    onSuccess: () => {
      passwordForm.reset()
    },
    onError: (error) => {
      if (isAxiosError(error) && error.response?.status === 401) {
        passwordForm.setError('currentPassword', { message: 'Incorrect password.' })
        return
      }
      passwordForm.setError('root', { message: 'Failed to change password. Please try again.' })
    },
  })

  return (
    <div className="max-w-xl">
      <h1 className="mb-8 text-2xl font-semibold text-gray-900">Profile</h1>

      {/* Account info */}
      <section className="mb-8 rounded-xl border border-gray-200 bg-white p-6">
        <h2 className="mb-4 text-sm font-semibold text-gray-700">Account</h2>
        <div className="flex flex-col gap-4">
          <Field label="Username" value={user?.username ?? '—'} />
          <Field label="Email" value={user?.email ?? '—'} />
          <div>
            <p className="text-xs font-medium text-gray-500">Email verified</p>
            <span className={`mt-0.5 inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium ${
              user?.emailVerified
                ? 'bg-green-50 text-green-700'
                : 'bg-yellow-50 text-yellow-700'
            }`}>
              {user?.emailVerified ? 'Verified' : 'Not verified'}
            </span>
          </div>
        </div>
      </section>

      {/* Edit display name */}
      <section className="mb-8 rounded-xl border border-gray-200 bg-white p-6">
        <h2 className="mb-4 text-sm font-semibold text-gray-700">Display name</h2>
        <form
          onSubmit={profileForm.handleSubmit(values => updateProfile.mutate(values))}
          noValidate
          className="flex flex-col gap-4"
        >
          <div>
            <input
              {...profileForm.register('displayName')}
              type="text"
              autoComplete="name"
              className="w-full rounded-md border border-gray-300 px-3 py-2 text-sm text-gray-900 focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500"
            />
            {profileForm.formState.errors.displayName && (
              <p className="mt-1 text-xs text-red-600">
                {profileForm.formState.errors.displayName.message}
              </p>
            )}
          </div>

          {profileForm.formState.errors.root && (
            <p className="rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">
              {profileForm.formState.errors.root.message}
            </p>
          )}

          {updateProfile.isSuccess && (
            <p className="rounded-md bg-green-50 px-3 py-2 text-sm text-green-700">
              Display name updated.
            </p>
          )}

          <div>
            <button
              type="submit"
              disabled={updateProfile.isPending || !profileForm.formState.isDirty}
              className="rounded-md bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-700 focus:outline-none focus:ring-2 focus:ring-indigo-500 focus:ring-offset-2 disabled:opacity-60 transition-colors"
            >
              {updateProfile.isPending ? 'Saving…' : 'Save'}
            </button>
          </div>
        </form>
      </section>

      {/* Change password */}
      <section className="rounded-xl border border-gray-200 bg-white p-6">
        <h2 className="mb-4 text-sm font-semibold text-gray-700">Change password</h2>
        <form
          onSubmit={passwordForm.handleSubmit(values => changePassword.mutate(values))}
          noValidate
          className="flex flex-col gap-4"
        >
          <div>
            <label htmlFor="currentPassword" className="mb-1 block text-sm font-medium text-gray-700">
              Current password
            </label>
            <input
              {...passwordForm.register('currentPassword')}
              id="currentPassword"
              type="password"
              autoComplete="current-password"
              className="w-full rounded-md border border-gray-300 px-3 py-2 text-sm text-gray-900 focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500"
            />
            {passwordForm.formState.errors.currentPassword && (
              <p className="mt-1 text-xs text-red-600">
                {passwordForm.formState.errors.currentPassword.message}
              </p>
            )}
          </div>

          <div>
            <label htmlFor="newPassword" className="mb-1 block text-sm font-medium text-gray-700">
              New password
            </label>
            <input
              {...passwordForm.register('newPassword')}
              id="newPassword"
              type="password"
              autoComplete="new-password"
              className="w-full rounded-md border border-gray-300 px-3 py-2 text-sm text-gray-900 focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500"
            />
            {passwordForm.formState.errors.newPassword && (
              <p className="mt-1 text-xs text-red-600">
                {passwordForm.formState.errors.newPassword.message}
              </p>
            )}
          </div>

          <div>
            <label htmlFor="confirmPassword" className="mb-1 block text-sm font-medium text-gray-700">
              Confirm new password
            </label>
            <input
              {...passwordForm.register('confirmPassword')}
              id="confirmPassword"
              type="password"
              autoComplete="new-password"
              className="w-full rounded-md border border-gray-300 px-3 py-2 text-sm text-gray-900 focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500"
            />
            {passwordForm.formState.errors.confirmPassword && (
              <p className="mt-1 text-xs text-red-600">
                {passwordForm.formState.errors.confirmPassword.message}
              </p>
            )}
          </div>

          {passwordForm.formState.errors.root && (
            <p className="rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">
              {passwordForm.formState.errors.root.message}
            </p>
          )}

          {changePassword.isSuccess && (
            <p className="rounded-md bg-green-50 px-3 py-2 text-sm text-green-700">
              Password changed successfully.
            </p>
          )}

          <div>
            <button
              type="submit"
              disabled={changePassword.isPending}
              className="rounded-md bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-700 focus:outline-none focus:ring-2 focus:ring-indigo-500 focus:ring-offset-2 disabled:opacity-60 transition-colors"
            >
              {changePassword.isPending ? 'Changing…' : 'Change password'}
            </button>
          </div>
        </form>
      </section>

      {user !== null ? <DangerZone accountEmail={user.email} /> : null}
    </div>
  )
}
