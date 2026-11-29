import { useCallback, useEffect, useState } from 'react'
import { Anchor, Button, Center, Group, Loader, Modal, Paper, Stack, Table, Text } from '@mantine/core'
import { notifications } from '@mantine/notifications'
import { IconArrowBackUp, IconMoodEmpty } from '@tabler/icons-react'
import { Link } from 'react-router'
import { api } from '../api'
import { formatDateTime } from '../format'
import { PageHeader } from '../layout/PageHeader'

export function ClaimsPage() {
  const [claims, setClaims] = useState(null)
  const [undoing, setUndoing] = useState(null)
  const [saving, setSaving] = useState(false)

  const loadClaims = useCallback(() => {
    api.get('/claims')
      .then(setClaims)
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load claims', message: error.message }))
  }, [])

  useEffect(loadClaims, [loadClaims])

  // Deleting a claim puts the item back in storage and reopens its lost report.
  async function undoClaim() {
    setSaving(true)
    try {
      await api.delete(`/claims/${undoing.claimId}`)
      notifications.show({ color: 'teal', message: `${undoing.itemName} is back in storage.` })
      setUndoing(null)
      loadClaims()
    } catch (error) {
      notifications.show({ color: 'red', title: 'Could not undo claim', message: error.message })
    } finally {
      setSaving(false)
    }
  }

  return (
    <>
      <PageHeader title="Claims" description="Items returned to their owners. Approve a claim from the item's page." />

      <Modal opened={undoing !== null} onClose={() => setUndoing(null)} title="Undo claim?" centered>
        <Text size="sm">{undoing?.itemName} goes back to stored and its lost report reopens.</Text>
        <Group justify="flex-end" mt="lg">
          <Button variant="default" onClick={() => setUndoing(null)}>Cancel</Button>
          <Button color="red" loading={saving} onClick={undoClaim}>Undo claim</Button>
        </Group>
      </Modal>

      <Paper withBorder>
        {claims === null ? (
          <Center p="xl"><Loader /></Center>
        ) : claims.length === 0 ? (
          <Stack align="center" gap="xs" p="xl" c="dimmed">
            <IconMoodEmpty size={32} />
            <Text>No claims yet.</Text>
          </Stack>
        ) : (
          <Table.ScrollContainer minWidth={800}>
            <Table striped verticalSpacing="sm" horizontalSpacing="md">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Item</Table.Th>
                  <Table.Th>Claimant</Table.Th>
                  <Table.Th>Lost report</Table.Th>
                  <Table.Th>Approved by</Table.Th>
                  <Table.Th>Claimed on</Table.Th>
                  <Table.Th />
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {claims.map((claim) => (
                  <Table.Tr key={claim.claimId}>
                    <Table.Td>
                      <Anchor component={Link} to={`/items/${claim.itemId}`} size="sm" fw={500}>{claim.itemName}</Anchor>
                    </Table.Td>
                    <Table.Td>{claim.claimantName}</Table.Td>
                    <Table.Td>{claim.reportName ?? <Text span c="dimmed" size="sm">Walk-in</Text>}</Table.Td>
                    <Table.Td>{claim.approvedByName}</Table.Td>
                    <Table.Td>{formatDateTime(claim.claimDate)}</Table.Td>
                    <Table.Td>
                      <Button size="xs" variant="subtle" color="red" leftSection={<IconArrowBackUp size={14} />}
                        onClick={() => setUndoing(claim)}>
                        Undo
                      </Button>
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
