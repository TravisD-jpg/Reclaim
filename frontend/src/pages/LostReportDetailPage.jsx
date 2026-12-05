import { useCallback, useEffect, useState } from 'react'
import { Anchor, Badge, Button, Center, Grid, Group, Loader, Paper, Stack, Table, Text, Title } from '@mantine/core'
import { notifications } from '@mantine/notifications'
import { IconArrowLeft, IconRefresh, IconSearch } from '@tabler/icons-react'
import { Link, useNavigate, useParams } from 'react-router'
import { api } from '../api'
import { useAuth } from '../auth/authContext'
import { Field, Section } from '../components/DetailSection'
import { StatusBadge } from '../components/StatusBadge'
import { formatDate } from '../format'

// One lost report and the stored items Smart Search thinks it describes.
export function LostReportDetailPage() {
  const { id } = useParams()
  const { isStaff } = useAuth()
  const navigate = useNavigate()
  const [report, setReport] = useState(null)
  const [matches, setMatches] = useState(null)
  const [notFound, setNotFound] = useState(false)
  const [refreshing, setRefreshing] = useState(false)

  const load = useCallback(() => {
    Promise.all([api.get(`/lost-reports/${id}`), api.get(`/lost-reports/${id}/matches`)])
      .then(([reportResult, matchResults]) => {
        setReport(reportResult)
        setMatches(matchResults)
      })
      .catch((error) => {
        setNotFound(true)
        notifications.show({ color: 'red', title: 'Could not load report', message: error.message })
      })
  }, [id])

  useEffect(load, [load])

  async function refreshMatches() {
    setRefreshing(true)
    try {
      setMatches(await api.post(`/lost-reports/${id}/matches`))
    } catch (error) {
      notifications.show({ color: 'red', title: 'Could not search again', message: error.message })
    } finally {
      setRefreshing(false)
    }
  }

  if (notFound) return <><BackLink /><Text mt="md">This report could not be found.</Text></>
  if (!report) return <Center p="xl"><Loader /></Center>

  return (
    <>
      <BackLink />
      <Group gap="sm" mt="md" mb="lg">
        <Title order={2}>{report.name}</Title>
        <StatusBadge status={report.status} />
      </Group>

      <Grid>
        <Grid.Col span={{ base: 12, md: 4 }}>
          <Section title="Report">
            {report.description && <Text mb="md">{report.description}</Text>}
            <Stack gap="sm">
              <Field label="Category" value={report.categoryName} />
              <Field label="Last seen" value={report.building} />
              <Field label="Date lost" value={formatDate(report.dateLost)} />
              {isStaff && <Field label="Reported by" value={report.reporterName} />}
            </Stack>
          </Section>
        </Grid.Col>

        <Grid.Col span={{ base: 12, md: 8 }}>
          <Paper withBorder p="md" h="100%">
            <Group justify="space-between" mb="sm">
              <Title order={4}>Possible matches</Title>
              {report.status === 'open' && (
                <Button variant="default" size="xs" leftSection={<IconRefresh size={14} />} loading={refreshing} onClick={refreshMatches}>
                  Search again
                </Button>
              )}
            </Group>
            {matches.length === 0 ? (
              <Stack align="center" gap="xs" p="lg" c="dimmed">
                <IconSearch size={28} />
                <Text size="sm" ta="center">No matches yet. New items are checked against this report as staff log them.</Text>
              </Stack>
            ) : (
              <>
                <Table.ScrollContainer minWidth={520}>
                  <Table highlightOnHover verticalSpacing="sm">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Item</Table.Th>
                        <Table.Th>Found at</Table.Th>
                        <Table.Th>Date found</Table.Th>
                        <Table.Th>Match</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {matches.map((match) => (
                        <Table.Tr key={match.itemId} onClick={() => navigate(`/items/${match.itemId}`)} style={{ cursor: 'pointer' }}>
                          <Table.Td>
                            <Text fw={500} size="sm">{match.name}</Text>
                            {match.description && <Text c="dimmed" size="xs" lineClamp={1}>{match.description}</Text>}
                          </Table.Td>
                          <Table.Td>{match.building ?? '—'}</Table.Td>
                          <Table.Td>{formatDate(match.dateFound)}</Table.Td>
                          <Table.Td><ScoreBadge score={match.score} /></Table.Td>
                        </Table.Tr>
                      ))}
                    </Table.Tbody>
                  </Table>
                </Table.ScrollContainer>
                <Text size="xs" c="dimmed" mt="sm">
                  The score combines how closely the descriptions match with the category, building and dates. Open an item to see where to pick it up.
                </Text>
              </>
            )}
          </Paper>
        </Grid.Col>
      </Grid>
    </>
  )
}

function ScoreBadge({ score }) {
  const color = score >= 80 ? 'teal' : score >= 65 ? 'akronGold' : 'gray'
  return <Badge color={color} variant="light">{Math.round(score)}%</Badge>
}

function BackLink() {
  return (
    <Anchor component={Link} to="/lost-reports" size="sm">
      <Group gap={4}><IconArrowLeft size={14} />Back to lost reports</Group>
    </Anchor>
  )
}
