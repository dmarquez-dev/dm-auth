import { Link, useNavigate } from 'react-router-dom'

import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { isAxiosError } from 'axios'

import { authApi } from '../api/authApi'
import { apiErrorMessage } from '../api/errorMessage'
import { newPasswordSchema } from '../auth/passwordRules'

const schema = z
  .object({
    email: z.string().min(1, 'Email is required').email('Enter a valid email'),
    username: z
      .string()
      .min(3, 'Username must be at least 3 characters')
      .max(100, 'Username must be 100 characters or fewer')
      .regex(/^[a-zA-Z0-9_-]+$/, 'Username may only contain letters, numbers, _ and -'),
    displayName: z
      .string()
      .min(1, 'Display name is required')
      .max(100, 'Display name must be 100 characters or fewer'),
    password: newPasswordSchema('Password'),
    confirmPassword: z.string().min(1, 'Please confirm your password'),
  })
  .refine(values => values.password === values.confirmPassword, {
    message: 'Passwords do not match',
    path: ['confirmPassword'],
  })

type FormValues = z.infer<typeof schema>

// The names the API gives the form's fields in a validation error's `errors` object.
const API_FIELDS = [
  { apiName: 'Email', field: 'email' },
  { apiName: 'Username', field: 'username' },
  { apiName: 'DisplayName', field: 'displayName' },
  { apiName: 'Password', field: 'password' },
] as const

interface ValidationErrorBody {
  errors?: Partial<Record<string, string[]>>
}

// The first message the API sent for each field of the form it named in a 400.
const apiFieldErrors = (error: unknown) => {
  if (!isAxiosError<ValidationErrorBody | null>(error) || error.response?.status !== 400) return []
  const errors = error.response.data?.errors
  return API_FIELDS.flatMap(({ apiName, field }) => {
    const message = errors?.[apiName]?.[0]
    return message ? [{ field, message }] : []
  })
}

export function RegisterPage() {
  const navigate = useNavigate()

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({ resolver: zodResolver(schema) })

  const onSubmit = async (values: FormValues) => {
    try {
      await authApi.register({
        email: values.email,
        username: values.username,
        displayName: values.displayName,
        password: values.password,
      })
      navigate('/login?registered=1', { replace: true })
    } catch (error) {
      const fieldErrors = apiFieldErrors(error)
      if (fieldErrors.length > 0) {
        fieldErrors.forEach(({ field, message }) => setError(field, { message }))
        return
      }
      setError('root', { message: apiErrorMessage(error as Error, 'Something went wrong. Please try again.') })
    }
  }

  return (
    <>
      <h1 className="title mb-6">Create account</h1>

      <form onSubmit={handleSubmit(onSubmit)} noValidate className="flex flex-col gap-4">
        <div>
          <label htmlFor="email" className="field-label">
            Email
          </label>
          <input
            {...register('email')}
            id="email"
            type="email"
            autoComplete="email"
            className="field"
          />
          {errors.email && (
            <p className="field-error">{errors.email.message}</p>
          )}
        </div>

        <div>
          <label htmlFor="username" className="field-label">
            Username
          </label>
          <input
            {...register('username')}
            id="username"
            type="text"
            autoComplete="username"
            className="field"
          />
          {errors.username && (
            <p className="field-error">{errors.username.message}</p>
          )}
        </div>

        <div>
          <label htmlFor="displayName" className="field-label">
            Display name
          </label>
          <input
            {...register('displayName')}
            id="displayName"
            type="text"
            autoComplete="name"
            className="field"
          />
          {errors.displayName && (
            <p className="field-error">{errors.displayName.message}</p>
          )}
        </div>

        <div>
          <label htmlFor="password" className="field-label">
            Password
          </label>
          <input
            {...register('password')}
            id="password"
            type="password"
            autoComplete="new-password"
            className="field"
          />
          {errors.password && (
            <p className="field-error">{errors.password.message}</p>
          )}
        </div>

        <div>
          <label htmlFor="confirmPassword" className="field-label">
            Confirm password
          </label>
          <input
            {...register('confirmPassword')}
            id="confirmPassword"
            type="password"
            autoComplete="new-password"
            className="field"
          />
          {errors.confirmPassword && (
            <p className="field-error">{errors.confirmPassword.message}</p>
          )}
        </div>

        {errors.root && (
          <p role="alert" className="banner-danger">
            {errors.root.message}
          </p>
        )}

        <button
          type="submit"
          disabled={isSubmitting}
          className="btn-primary mt-1 w-full"
        >
          {isSubmitting ? 'Creating account…' : 'Create account'}
        </button>
      </form>

      <p className="mt-6 text-center text-muted">
        Already have an account?{' '}
        <Link to="/login" className="link">
          Sign in
        </Link>
      </p>
    </>
  )
}
