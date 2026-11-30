import { useEffect, useState } from 'react'
import { Anchor, Badge, Button, Center, Group, Loader, Paper, SegmentedControl, Select, Stack, Table, Text } from '@mantine/core'
import { notifications } from '@mantine/notifications'
import { IconMoodEmpty, IconX } from '@tabler/icons-react'
import { Link, useSearchParams } from 'react-router'
import { api } from '../api'
import { formatDateTime } from '../format'
import { PageHeader } from '../layout/PageHeader'

const resultOptions = [
  { value: 'false', label: 'Failed' },
  { value: 'true', label: 'Passed' },
  { value: 'all', label: 'All' },
]

// Staff review of Identity Verification attempts, filtered by result, claimant, or item (?itemId= from an item page).
export function VerificationPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const itemId = searchParams.get('itemId')
  const [result, setResult] = useState('false')
  const [userId, setUserId] = useState(null)
  const [users, setUsers] = useState([])
  const [attempts, setAttempts] = useState(null)

  useEffect(() => {
    api.get('/users')
      .then(setUsers)
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load accounts', message: error.message }))
  }, [])

  useEffect(() => {
    let ignore = false // Drop a response that arrives after the filters change again.
    const query = new URLSearchParams()
    if (result !== 'all') query.set('passed', result)
    if (userId) query.set('userId', userId)
    if (itemId) query.set('itemId', itemId)
    api.get(`/verification-attempts?${query}`)
      .then((list) => !ignore && setAttempts(list))
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load attempts', message: error.message }))
    return () => { ignore = true }
  }, [result, userId, itemId])

  const userOptions = users.map((user) => ({ value: String(user.userId), label: `${user.name} (${user.email})` }))
  const itemName = itemId && attempts?.[0]?.itemName

  return (
    <>
      <PageHeader title="Verification" description="Identity checks at the desk. Repeated failures can mean someone is trying to claim items that aren't theirs." />

      <Group mb="md" align="flex-end">
        <SegmentedControl data={resultOptions} value={result} onChange={setResult} />
        <Select placeholder="Any claimant" data={userOptions} value={userId} onChange={setUserId} searchable clearable w={300} />
        {itemId && (
          <Button variant="light" rightSection={<IconX size={14} />} onClick={() => setSearchParams({})}>
            Item: {itemName ?? `#${itemId}`}
          </Button>
        )}
      </Group>

      <Paper withBorder>
        {attempts === null ? (
          <Center p="xl"><Loader /></Center>
        ) : attempts.length === 0 ? (
          <Stack align="center" gap="xs" p="xl" c="dimmed">
            <IconMoodEmpty size={32} />
            <Text>No attempts match these filters.</Text>
          </Stack>
        ) : (
          <Table.ScrollContainer minWidth={700}>
            <Table striped verticalSpacing="sm" horizontalSpacing="md">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>When</Table.Th>
                  <Table.Th>Item</Table.Th>
                  <Table.Th>Claimant</Table.Th>
                  <Table.Th>Result</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {attempts.map((attempt) => (
                  <Table.Tr key={attempt.attemptId}>
                    <Table.Td>{formatDateTime(attempt.attemptTime)}</Table.Td>
                    <Table.Td>
                      <Anchor component={Link} to={`/items/${attempt.itemId}`} size="sm">{attempt.itemName}</Anchor>
                    </Table.Td>
                    <Table.Td>
                      <Text size="sm">{attempt.userName}</Text>
                      <Text size="xs" c="dimmed">{attempt.userEmail}</Text>
                    </Table.Td>
                    <Table.Td>
                      <Badge color={attempt.passed ? 'teal' : 'red'} variant="light">{attempt.passed ? 'Passed' : 'Failed'}</Badge>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </Paper>
    </>
  )
}
