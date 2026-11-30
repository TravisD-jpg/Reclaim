import { Paper, Text, Title } from '@mantine/core'

// Titled card used on the detail pages.
export function Section({ title, children }) {
  return (
    <Paper withBorder p="md" h="100%">
      <Title order={4} mb="sm">{title}</Title>
      {children}
    </Paper>
  )
}

// Small uppercase label above a value, or a dash when there is no value.
export function Field({ label, value }) {
  return (
    <div>
      <Text size="xs" c="dimmed" tt="uppercase" fw={600}>{label}</Text>
      <Text size="sm">{value ?? '—'}</Text>
    </div>
  )
}
