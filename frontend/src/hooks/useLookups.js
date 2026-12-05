import { useEffect, useState } from 'react'
import { notifications } from '@mantine/notifications'
import { api } from '../api'

const toOption = (location) => ({
  value: String(location.locationId),
  label: location.roomOrArea ? `${location.building} – ${location.roomOrArea}` : location.building,
})

// Categories and locations for filters and form dropdowns, shaped as Mantine Select options.
export function useLookups() {
  const [lookups, setLookups] = useState({ categoryOptions: [], locationOptions: [], dropoffOptions: [] })

  useEffect(() => {
    Promise.all([api.get('/categories'), api.get('/locations')])
      .then(([categories, locations]) => setLookups({
        categoryOptions: categories.map((category) => ({ value: String(category.categoryId), label: category.name })),
        locationOptions: locations.map(toOption),
        dropoffOptions: locations.filter((location) => location.isDropoffPoint).map(toOption),
      }))
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load filters', message: error.message }))
  }, [])

  return lookups
}
