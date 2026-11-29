export function statusLabel(status: string): string {
  switch (status) {
    case 'Pending': return 'Chờ xác nhận';
    case 'Confirmed': return 'Đã xác nhận';
    case 'Cancelled': return 'Đã hủy';
    case 'Completed': return 'Đã hoàn thành';
    default: return status;
  }
}

export function statusClass(status: string): string {
  switch (status) {
    case 'Pending': return 'bg-yellow-100 text-yellow-800';
    case 'Confirmed': return 'bg-green-100 text-green-800';
    case 'Cancelled': return 'bg-red-100 text-red-800';
    case 'Completed': return 'bg-gray-200 text-gray-700';
    default: return 'bg-gray-100 text-gray-700';
  }
}