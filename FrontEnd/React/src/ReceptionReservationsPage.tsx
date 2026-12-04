import { useEffect, useMemo, useRef, useState } from "react";
import {
    ApiError,
    cancelReservation,
    createReservation,
    getAvailableTables,
    getReservations,
    updateReservation,
} from "./services/api";
import type {
    AvailableTableResponse,
    ReservationRequest,
    ReservationResponse,
} from "./services/api";
import "./reception-reservations.css";

type ReservationTableOption = AvailableTableResponse & {
    isCurrentReservation?: boolean;
};

function toLocalDateKey(value: Date): string {
    const year = value.getFullYear();
    const month = String(value.getMonth() + 1).padStart(2, "0");
    const day = String(value.getDate()).padStart(2, "0");
    return `${year}-${month}-${day}`;
}

function fromDateAndTime(date: string, time: string): string {
    return new Date(`${date}T${time}:00`).toISOString();
}

function formatTime(value: string): string {
    return new Intl.DateTimeFormat(undefined, {
        hour: "numeric",
        minute: "2-digit",
    }).format(new Date(value));
}

function formatDate(value: string): string {
    return new Intl.DateTimeFormat(undefined, {
        weekday: "long",
        month: "short",
        day: "numeric",
    }).format(new Date(value));
}

export default function ReceptionReservationsPage() {
    const [reservations, setReservations] = useState<ReservationResponse[]>([]);
    const [availableTables, setAvailableTables] = useState<ReservationTableOption[]>([]);
    const [selectedDate, setSelectedDate] = useState(() => toLocalDateKey(new Date()));
    const [selectedId, setSelectedId] = useState<number | null>(null);
    const [loading, setLoading] = useState(true);
    const [saving, setSaving] = useState(false);
    const [availabilityLoading, setAvailabilityLoading] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [editing, setEditing] = useState(false);
    const [date, setDate] = useState(() => toLocalDateKey(new Date()));
    const [startTime, setStartTime] = useState("18:00");
    const [duration, setDuration] = useState("60");
    const [partySize, setPartySize] = useState("4");
    const [tableId, setTableId] = useState("");
    const availabilityRequestId = useRef(0);

    const loadReservations = async () => {
        setLoading(true);
        setError(null);
        try {
            setReservations(await getReservations());
        } catch (caughtError) {
            setError(caughtError instanceof Error ? caughtError.message : "Could not load reservations.");
        } finally {
            setLoading(false);
        }
    };

    useEffect(() => {
        void loadReservations();
    }, []);

    const selected = reservations.find((item) => item.id === selectedId) ?? null;

    const dayReservations = useMemo(() => reservations
        .filter((item) => item.status !== "Cancelled")
        .filter((item) => toLocalDateKey(new Date(item.startsAtUtc)) === selectedDate)
        .sort((a, b) => new Date(a.startsAtUtc).getTime() - new Date(b.startsAtUtc).getTime()),
    [reservations, selectedDate]);

    const weekDays = useMemo(() => {
        const anchor = new Date(`${selectedDate}T12:00:00`);
        const start = new Date(anchor);
        start.setDate(anchor.getDate() - anchor.getDay());
        return Array.from({ length: 7 }, (_, index) => {
            const day = new Date(start);
            day.setDate(start.getDate() + index);
            return day;
        });
    }, [selectedDate]);

    const loadAvailable = async (
        nextDate = date,
        nextTime = startTime,
        nextDuration = duration,
        nextPartySize = partySize,
        currentReservation: ReservationResponse | null = selected,
    ) => {
        const requestId = ++availabilityRequestId.current;
        const size = Number(nextPartySize);
        if (!nextDate || !nextTime || !Number.isFinite(size) || size <= 0) {
            setAvailableTables([]);
            setTableId("");
            setAvailabilityLoading(false);
            return;
        }
        const start = new Date(`${nextDate}T${nextTime}:00`);
        const end = new Date(start.getTime() + Number(nextDuration) * 60_000);
        setAvailabilityLoading(true);
        try {
            const tables: ReservationTableOption[] = await getAvailableTables(
                start.toISOString(),
                end.toISOString(),
                size,
            );
            if (requestId !== availabilityRequestId.current) return;
            if (currentReservation && size <= currentReservation.partySize) {
                const currentTable = {
                    id: currentReservation.diningTableId,
                    tableNumber: currentReservation.tableNumber,
                    seatCount: currentReservation.partySize,
                    isCurrentReservation: true,
                };
                if (!tables.some((item) => item.id === currentTable.id)) {
                    tables.push(currentTable);
                }
            }
            setAvailableTables(tables);
            setTableId((currentTableId) => tables.some((item) => item.id === Number(currentTableId))
                ? currentTableId
                : tables.length > 0 ? String(tables[0].id) : "");
        } catch (caughtError) {
            if (requestId !== availabilityRequestId.current) return;
            setAvailableTables([]);
            setTableId("");
            setError(caughtError instanceof Error ? caughtError.message : "Could not check table availability.");
        } finally {
            if (requestId === availabilityRequestId.current) {
                setAvailabilityLoading(false);
            }
        }
    };

    useEffect(() => {
        void loadAvailable();
        return () => {
            availabilityRequestId.current += 1;
        };
    }, [date, startTime, duration, partySize, editing]);

    const beginCreate = () => {
        setEditing(true);
        setSelectedId(null);
        setDate(selectedDate);
        setTableId("");
        setError(null);
    };

    const beginEdit = (reservation: ReservationResponse) => {
        const start = new Date(reservation.startsAtUtc);
        const end = new Date(reservation.endsAtUtc);
        setEditing(true);
        setDate(toLocalDateKey(start));
        setStartTime(`${String(start.getHours()).padStart(2, "0")}:${String(start.getMinutes()).padStart(2, "0")}`);
        setDuration(String(Math.max(1, Math.round((end.getTime() - start.getTime()) / 60_000))));
        setPartySize(String(reservation.partySize));
        setTableId(String(reservation.diningTableId));
        setError(null);
    };

    const saveReservation = async () => {
        if (!tableId) {
            setError("Select an available table.");
            return;
        }
        if (availabilityLoading || !availableTables.some((table) => table.id === Number(tableId))) {
            setError("That table is no longer available. Choose a table from the refreshed availability list.");
            return;
        }
        setSaving(true);
        setError(null);
        const request: ReservationRequest = {
            diningTableId: Number(tableId),
            startsAt: fromDateAndTime(date, startTime),
            endsAt: new Date(
                new Date(`${date}T${startTime}:00`).getTime() + Number(duration) * 60_000,
            ).toISOString(),
            partySize: Number(partySize),
        };
        try {
            if (editing && selected) {
                await updateReservation(selected.id, request);
            } else {
                await createReservation(request);
            }
            await loadReservations();
            setSelectedDate(date);
            setEditing(false);
        } catch (caughtError) {
            const detail = caughtError instanceof ApiError
                ? caughtError.message
                : caughtError instanceof Error ? caughtError.message : "Could not save reservation.";
            if (caughtError instanceof ApiError && caughtError.status === 409) {
                await loadAvailable(date, startTime, duration, partySize);
            }
            setError(detail);
        } finally {
            setSaving(false);
        }
    };

    const cancelSelected = async () => {
        if (!selected) return;
        const cancelledReservation = selected;
        const cancelledStart = new Date(cancelledReservation.startsAtUtc);
        const cancelledDuration = String(Math.max(
            1,
            Math.round((new Date(cancelledReservation.endsAtUtc).getTime() - cancelledStart.getTime()) / 60_000),
        ));
        const cancelledDate = toLocalDateKey(cancelledStart);
        const cancelledTime = `${String(cancelledStart.getHours()).padStart(2, "0")}:${String(cancelledStart.getMinutes()).padStart(2, "0")}`;
        const cancelledPartySize = String(cancelledReservation.partySize);
        setSaving(true);
        setError(null);
        try {
            await cancelReservation(cancelledReservation.id);
            await loadReservations();
            setSelectedDate(cancelledDate);
            setDate(cancelledDate);
            setStartTime(cancelledTime);
            setDuration(cancelledDuration);
            setPartySize(cancelledPartySize);
            setSelectedId(null);
            await loadAvailable(
                cancelledDate,
                cancelledTime,
                cancelledDuration,
                cancelledPartySize,
                null,
            );
        } catch (caughtError) {
            setError(caughtError instanceof Error ? caughtError.message : "Could not cancel reservation.");
        } finally {
            setSaving(false);
        }
    };

    return (
        <main className="reception-page">
            <header className="reception-header">
                <div>
                    <p className="eyebrow">FRONT OF HOUSE</p>
                    <h1>Reservations</h1>
                </div>
                <button type="button" className="primary-button" onClick={beginCreate}>New reservation</button>
            </header>

            {error && <div className="reception-error" role="alert">{error}</div>}

            <div className="reception-calendar" aria-label="Reservation date selector">
                {weekDays.map((day) => {
                    const key = toLocalDateKey(day);
                    const count = reservations.filter((item) =>
                        item.status !== "Cancelled" && toLocalDateKey(new Date(item.startsAtUtc)) === key,
                    ).length;
                    return (
                        <button
                            key={key}
                            type="button"
                            className={key === selectedDate ? "selected" : ""}
                            onClick={() => setSelectedDate(key)}
                        >
                            <span>{new Intl.DateTimeFormat(undefined, { weekday: "short" }).format(day)}</span>
                            <strong>{day.getDate()}</strong>
                            {count > 0 && <small>{count}</small>}
                        </button>
                    );
                })}
            </div>

            <div className="reception-grid">
                <section className="reservation-list-panel" aria-labelledby="reservation-list-title">
                    <div className="reservation-panel-heading">
                        <div>
                            <p className="eyebrow">{formatDate(`${selectedDate}T12:00:00`)}</p>
                            <h2 id="reservation-list-title">Booking list</h2>
                        </div>
                        <span>{dayReservations.length} bookings</span>
                    </div>

                    {loading ? (
                        <p className="reservation-empty">Loading reservations...</p>
                    ) : dayReservations.length === 0 ? (
                        <p className="reservation-empty">No reservations for this date.</p>
                    ) : (
                        <div className="reservation-list">
                            {dayReservations.map((reservation) => (
                                <button
                                    type="button"
                                    key={reservation.id}
                                    className={`reservation-row${selectedId === reservation.id ? " selected" : ""}`}
                                    onClick={() => {
                                        setSelectedId(reservation.id);
                                        setEditing(false);
                                    }}
                                >
                                    <span className="reservation-time">{formatTime(reservation.startsAtUtc)}</span>
                                    <span className="reservation-summary">
                                        <strong>Table {reservation.tableNumber}</strong>
                                        <small>{reservation.partySize} guests</small>
                                    </span>
                                    <span className="reservation-status">{reservation.status}</span>
                                </button>
                            ))}
                        </div>
                    )}
                </section>

                <aside className="reservation-details-panel">
                    {editing ? (
                        <>
                            <div className="reservation-panel-heading">
                                <div>
                                    <p className="eyebrow">{selected ? "Move or edit" : "Walk-in booking"}</p>
                                    <h2>{selected ? `Reservation #${selected.id}` : "New reservation"}</h2>
                                </div>
                            </div>
                            <div className="reservation-form">
                                <label>Date<input type="date" value={date} onChange={(event) => setDate(event.target.value)} /></label>
                                <label>Time<input type="time" value={startTime} onChange={(event) => setStartTime(event.target.value)} /></label>
                                <label>Duration
                                    <select value={duration} onChange={(event) => setDuration(event.target.value)}>
                                        <option value="60">1 hour</option>
                                        <option value="90">1.5 hours</option>
                                        <option value="120">2 hours</option>
                                    </select>
                                </label>
                                <label>Party size<input type="number" min="1" value={partySize} onChange={(event) => setPartySize(event.target.value)} /></label>
                                <label>Available table
                                    <select value={tableId} onChange={(event) => setTableId(event.target.value)} disabled={availabilityLoading || availableTables.length === 0}>
                                        {availabilityLoading
                                            ? <option value="">Checking availability...</option>
                                            : availableTables.length === 0
                                                ? <option value="">No suitable tables available</option>
                                            : availableTables.map((table) => (
                                                <option key={table.id} value={table.id}>
                                                    {table.isCurrentReservation
                                                        ? `Table ${table.tableNumber} - current table, suitable for ${table.seatCount}+ guests`
                                                        : `Table ${table.tableNumber} - ${table.seatCount} seats`}
                                                </option>
                                            ))}
                                    </select>
                                </label>
                                <div className="reservation-form-actions">
                                    <button type="button" className="secondary-button" onClick={() => setEditing(false)}>Cancel</button>
                                    <button type="button" className="primary-button" disabled={saving || availabilityLoading || availableTables.length === 0} onClick={() => void saveReservation()}>
                                        {saving ? "Saving..." : selected ? "Save changes" : "Book table"}
                                    </button>
                                </div>
                            </div>
                        </>
                    ) : selected ? (
                        <>
                            <div className="reservation-panel-heading">
                                <div>
                                    <p className="eyebrow">Reservation details</p>
                                    <h2>Table {selected.tableNumber}</h2>
                                </div>
                            </div>
                            <dl className="reservation-details">
                                <div><dt>Date</dt><dd>{formatDate(selected.startsAtUtc)}</dd></div>
                                <div><dt>Time</dt><dd>{formatTime(selected.startsAtUtc)} - {formatTime(selected.endsAtUtc)}</dd></div>
                                <div><dt>Party</dt><dd>{selected.partySize} guests</dd></div>
                                <div><dt>Status</dt><dd>{selected.status}</dd></div>
                            </dl>
                            {selected.status === "Confirmed" && (
                                <div className="reservation-details-actions">
                                    <button type="button" className="secondary-button" onClick={() => beginEdit(selected)}>Move / edit</button>
                                    <button type="button" className="danger-button" disabled={saving} onClick={() => void cancelSelected()}>
                                        {saving ? "Cancelling..." : "Cancel reservation"}
                                    </button>
                                </div>
                            )}
                        </>
                    ) : (
                        <div className="reservation-no-selection">
                            <p className="eyebrow">TABLE AVAILABILITY</p>
                            <h2>Select a booking</h2>
                            <p>Choose a reservation to view details, move it, or cancel it.</p>
                        </div>
                    )}
                </aside>
            </div>
        </main>
    );
}
