import { useState } from 'react'
import { Alert, Button, Center, Group, Paper, PasswordInput, Stack, Text, TextInput, Title } from '@mantine/core'
import { useForm } from '@mantine/form'
import { IconAlertCircle, IconPackage } from '@tabler/icons-react'
import { Navigate, useLocation } from 'react-router'
import { useAuth } from '../auth/authContext'

export function LoginPage() {
  const { account, login } = useAuth()
  const location = useLocation()
  const [error, setError] = useState(null)
  const [submitting, setSubmitting] = useState(false)

  const form = useForm({
    initialValues: { email: '', password: '' },
    validate: {
      email: (value) => (/^\S+@\S+$/.test(value) ? null : 'Enter your UA email'),
      password: (value) => (value ? null : 'Enter your password'),
    },
  })

  // Once signed in, return to the page that sent us here.
  if (account) {
    return <Navigate to={location.state?.from ?? '/'} replace />
  }

  async function submit({ email, password }) {
    setError(null)
    setSubmitting(true)
    try {
      await login(email.trim(), password)
    } catch (loginError) {
      setError(loginError.message)
      setSubmitting(false)
    }
  }

  return (
    <Center mih="100vh" bg="akronBlue.9" p="md">
      <Paper withBorder shadow="md" p="xl" radius="md" w={400} component="form" onSubmit={form.onSubmit(submit)}>
        <Stack>
          <Group gap={8} justify="center">
            <IconPackage size={30} color="var(--mantine-color-akronGold-6)" />
            <Title order={2}>Reclaim</Title>
          </Group>
          <Text c="dimmed" size="sm" ta="center">University of Akron lost and found</Text>

          {error && <Alert color="red" icon={<IconAlertCircle size={18} />}>{error}</Alert>}

          <TextInput label="Email" placeholder="abc123@uakron.edu" autoComplete="username" autoFocus
            {...form.getInputProps('email')} />
          <PasswordInput label="Password" autoComplete="current-password" {...form.getInputProps('password')} />
          <Button type="submit" loading={submitting} fullWidth mt="xs">Log in</Button>
        </Stack>
      </Paper>
    </Center>
  )
}
