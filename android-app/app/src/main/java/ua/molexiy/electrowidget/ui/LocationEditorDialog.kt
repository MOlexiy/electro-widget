package ua.molexiy.electrowidget.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import ua.molexiy.electrowidget.core.AddressLookupItem
import ua.molexiy.electrowidget.core.CityAddressDisplayMode
import ua.molexiy.electrowidget.core.RegionCatalog
import ua.molexiy.electrowidget.core.RegionDefinition
import ua.molexiy.electrowidget.core.SavedLocationProfile
import ua.molexiy.electrowidget.core.YasnoAddressClient
import java.util.UUID

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun LocationEditorDialog(
    initial: SavedLocationProfile?,
    onDismiss: () -> Unit,
    onSave: (SavedLocationProfile) -> Unit
) {
    val scope = rememberCoroutineScope()
    val yasnoClient = remember { YasnoAddressClient() }

    var customLabel by remember { mutableStateOf(initial?.customLabel.orEmpty()) }
    var selectedRegion by remember {
        mutableStateOf(
            if (initial != null) RegionCatalog.getById(initial.providerId)
            else RegionCatalog.getById(RegionCatalog.KYIV_REGION)
        )
    }
    var regionSearch by remember { mutableStateOf("") }
    var regionPickerExpanded by remember { mutableStateOf(false) }

    var useAddressMode by remember {
        mutableStateOf(initial?.isCityAddress ?: (selectedRegion.yasnoAddress != null))
    }
    var selectedQueue by remember {
        mutableStateOf(
            initial?.subQueue?.takeIf { it in selectedRegion.availableQueues }
                ?: selectedRegion.defaultQueue
        )
    }
    var addressDisplayMode by remember {
        mutableStateOf(initial?.addressDisplayMode ?: CityAddressDisplayMode.ADDRESS_AND_GROUP)
    }

    // YASNO address state
    var cityQuery by remember { mutableStateOf(initial?.cityName.orEmpty()) }
    var selectedCity by remember {
        mutableStateOf(
            if (initial?.cityId != null && !initial.cityName.isNullOrBlank()) {
                AddressLookupItem(initial.cityId, initial.cityName)
            } else null
        )
    }
    var cityResults by remember { mutableStateOf<List<AddressLookupItem>>(emptyList()) }

    var streetQuery by remember { mutableStateOf(initial?.streetName.orEmpty()) }
    var selectedStreet by remember {
        mutableStateOf(
            if (initial?.streetId != null && !initial.streetName.isNullOrBlank()) {
                AddressLookupItem(initial.streetId, initial.streetName)
            } else null
        )
    }
    var streetResults by remember { mutableStateOf<List<AddressLookupItem>>(emptyList()) }

    var houseQuery by remember { mutableStateOf(initial?.houseName.orEmpty()) }
    var selectedHouse by remember {
        mutableStateOf(
            if (initial?.houseId != null && !initial.houseName.isNullOrBlank()) {
                AddressLookupItem(initial.houseId, initial.houseName)
            } else null
        )
    }
    var houseResults by remember { mutableStateOf<List<AddressLookupItem>>(emptyList()) }

    var addressLoading by remember { mutableStateOf(false) }
    var addressError by remember { mutableStateOf<String?>(null) }

    val yasnoConfig = selectedRegion.yasnoAddress

    // Debounced city search (for Dnipro oblast)
    LaunchedEffect(selectedRegion.id, useAddressMode, cityQuery) {
        if (yasnoConfig == null || !yasnoConfig.hasCities || !useAddressMode) {
            cityResults = emptyList()
            return@LaunchedEffect
        }
        if (selectedCity?.value == cityQuery || cityQuery.trim().length < 2) {
            cityResults = emptyList()
            return@LaunchedEffect
        }
        delay(350)
        addressLoading = true
        addressError = null
        runCatching {
            yasnoClient.searchCities(yasnoConfig.regionId, yasnoConfig.dsoId, cityQuery)
        }.onSuccess {
            cityResults = it.take(8)
        }.onFailure {
            addressError = "Помилка пошуку міста"
        }
        addressLoading = false
    }

    // Debounced street search
    LaunchedEffect(selectedRegion.id, useAddressMode, selectedCity?.id, streetQuery) {
        if (yasnoConfig == null || !useAddressMode) {
            streetResults = emptyList()
            return@LaunchedEffect
        }
        if (yasnoConfig.hasCities && selectedCity == null) {
            streetResults = emptyList()
            return@LaunchedEffect
        }
        if (selectedStreet?.value == streetQuery || streetQuery.trim().length < 2) {
            streetResults = emptyList()
            return@LaunchedEffect
        }
        delay(350)
        addressLoading = true
        addressError = null
        runCatching {
            yasnoClient.searchStreets(yasnoConfig.regionId, yasnoConfig.dsoId, selectedCity?.id, streetQuery)
        }.onSuccess {
            streetResults = it.take(8)
        }.onFailure {
            addressError = "Помилка пошуку вулиці"
        }
        addressLoading = false
    }

    // Debounced house search
    LaunchedEffect(selectedRegion.id, useAddressMode, selectedStreet?.id, houseQuery) {
        val street = selectedStreet
        if (yasnoConfig == null || !useAddressMode || street == null) {
            houseResults = emptyList()
            return@LaunchedEffect
        }
        if (selectedHouse?.value == houseQuery) {
            houseResults = emptyList()
            return@LaunchedEffect
        }
        delay(250)
        addressLoading = true
        addressError = null
        runCatching {
            yasnoClient.searchHouses(yasnoConfig.regionId, yasnoConfig.dsoId, selectedCity?.id, street.id, houseQuery)
        }.onSuccess {
            houseResults = it.take(12)
        }.onFailure {
            addressError = "Помилка пошуку будинку"
        }
        addressLoading = false
    }

    val filteredRegions = remember(regionSearch) {
        val q = regionSearch.trim().lowercase()
        if (q.isEmpty()) RegionCatalog.all
        else RegionCatalog.all.filter {
            it.displayName.lowercase().contains(q) ||
                it.operatorName.lowercase().contains(q) ||
                it.menuRegionLabel.lowercase().contains(q)
        }
    }

    val canSave = if (yasnoConfig != null && useAddressMode) {
        selectedStreet != null && selectedHouse != null && selectedQueue.isNotBlank()
    } else {
        selectedQueue.isNotBlank()
    }

    Dialog(
        onDismissRequest = onDismiss,
        properties = DialogProperties(usePlatformDefaultWidth = false)
    ) {
        Surface(
            modifier = Modifier
                .fillMaxWidth(0.94f)
                .heightIn(max = 680.dp),
            shape = RoundedCornerShape(20.dp),
            color = Color(0xFF1A1E26),
            tonalElevation = 6.dp
        ) {
            Column(
                modifier = Modifier
                    .padding(18.dp)
                    .verticalScroll(rememberScrollState())
            ) {
                Text(
                    text = if (initial == null) "Додати адресу / групу" else "Редагувати локацію",
                    color = Color(0xFFF8FAFC),
                    fontSize = 18.sp,
                    fontWeight = FontWeight.Bold
                )

                Spacer(modifier = Modifier.height(12.dp))

                // Custom label + quick preset chips
                OutlinedTextField(
                    value = customLabel,
                    onValueChange = { customLabel = it },
                    label = { Text("Назва (необов'язково)", fontSize = 12.sp) },
                    placeholder = { Text("Напр.: Дім, Батьки, Офіс", fontSize = 13.sp) },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                    colors = darkFieldColors()
                )
                Spacer(modifier = Modifier.height(6.dp))
                FlowRow(
                    horizontalArrangement = Arrangement.spacedBy(6.dp),
                    verticalArrangement = Arrangement.spacedBy(6.dp)
                ) {
                    listOf("Дім", "Батьки", "Друзі", "Офіс").forEach { preset ->
                        SmallPill(
                            text = preset,
                            selected = customLabel.equals(preset, ignoreCase = true),
                            onClick = { customLabel = preset }
                        )
                    }
                }

                Spacer(modifier = Modifier.height(14.dp))

                // Region picker
                Text(
                    text = "Регіон / оператор (${RegionCatalog.all.size})",
                    color = Color(0xFF94A3B8),
                    fontSize = 12.sp,
                    fontWeight = FontWeight.Medium
                )
                Spacer(modifier = Modifier.height(6.dp))
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .clip(RoundedCornerShape(12.dp))
                        .background(Color(0xFF252A35))
                        .border(1.dp, Color(0xFF334155), RoundedCornerShape(12.dp))
                        .clickable { regionPickerExpanded = !regionPickerExpanded }
                        .padding(horizontal = 12.dp, vertical = 12.dp)
                ) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = selectedRegion.displayName,
                                color = Color(0xFFF8FAFC),
                                fontSize = 14.sp,
                                fontWeight = FontWeight.SemiBold
                            )
                            Text(
                                text = selectedRegion.operatorName,
                                color = Color(0xFF94A3B8),
                                fontSize = 11.sp
                            )
                        }
                        Text(
                            text = if (regionPickerExpanded) "▲" else "▼",
                            color = Color(0xFF94A3B8),
                            fontSize = 12.sp
                        )
                    }
                }

                if (regionPickerExpanded) {
                    Spacer(modifier = Modifier.height(8.dp))
                    OutlinedTextField(
                        value = regionSearch,
                        onValueChange = { regionSearch = it },
                        placeholder = { Text("Пошук області або міста...", fontSize = 13.sp) },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                        colors = darkFieldColors()
                    )
                    Spacer(modifier = Modifier.height(6.dp))
                    Column(
                        modifier = Modifier
                            .fillMaxWidth()
                            .heightIn(max = 210.dp)
                            .clip(RoundedCornerShape(12.dp))
                            .background(Color(0xFF141820))
                            .verticalScroll(rememberScrollState())
                    ) {
                        filteredRegions.forEach { region ->
                            RegionRowItem(
                                region = region,
                                selected = region.id == selectedRegion.id,
                                onClick = {
                                    selectedRegion = region
                                    regionPickerExpanded = false
                                    regionSearch = ""
                                    if (selectedQueue !in region.availableQueues) {
                                        selectedQueue = region.defaultQueue
                                    }
                                    useAddressMode = region.yasnoAddress != null
                                    selectedCity = null
                                    cityQuery = ""
                                    selectedStreet = null
                                    streetQuery = ""
                                    selectedHouse = null
                                    houseQuery = ""
                                }
                            )
                        }
                    }
                }

                Spacer(modifier = Modifier.height(14.dp))

                // Mode switch for YASNO regions (Kyiv City & Dnipro)
                if (yasnoConfig != null) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.spacedBy(8.dp)
                    ) {
                        SmallPill(
                            text = "За адресою (YASNO)",
                            selected = useAddressMode,
                            onClick = { useAddressMode = true },
                            modifier = Modifier.weight(1f)
                        )
                        SmallPill(
                            text = "За групою",
                            selected = !useAddressMode,
                            onClick = { useAddressMode = false },
                            modifier = Modifier.weight(1f)
                        )
                    }
                    Spacer(modifier = Modifier.height(12.dp))
                }

                if (yasnoConfig != null && useAddressMode) {
                    if (yasnoConfig.hasCities) {
                        OutlinedTextField(
                            value = cityQuery,
                            onValueChange = {
                                cityQuery = it
                                selectedCity = null
                                selectedStreet = null
                                streetQuery = ""
                                selectedHouse = null
                                houseQuery = ""
                            },
                            label = { Text("Місто / населений пункт", fontSize = 12.sp) },
                            singleLine = true,
                            modifier = Modifier.fillMaxWidth(),
                            colors = darkFieldColors()
                        )
                        SuggestionList(cityResults) { item ->
                            selectedCity = item
                            cityQuery = item.value
                            cityResults = emptyList()
                        }
                        Spacer(modifier = Modifier.height(8.dp))
                    }

                    OutlinedTextField(
                        value = streetQuery,
                        onValueChange = {
                            streetQuery = it
                            selectedStreet = null
                            selectedHouse = null
                            houseQuery = ""
                        },
                        enabled = !yasnoConfig.hasCities || selectedCity != null,
                        label = { Text("Вулиця", fontSize = 12.sp) },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                        colors = darkFieldColors()
                    )
                    SuggestionList(streetResults) { item ->
                        selectedStreet = item
                        streetQuery = item.value
                        streetResults = emptyList()
                    }
                    Spacer(modifier = Modifier.height(8.dp))

                    OutlinedTextField(
                        value = houseQuery,
                        onValueChange = {
                            houseQuery = it
                            selectedHouse = null
                        },
                        enabled = selectedStreet != null,
                        label = { Text("Будинок", fontSize = 12.sp) },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                        colors = darkFieldColors()
                    )
                    SuggestionList(houseResults) { item ->
                        selectedHouse = item
                        houseQuery = item.value
                        houseResults = emptyList()
                        val st = selectedStreet ?: return@SuggestionList
                        scope.launch {
                            addressLoading = true
                            addressError = null
                            runCatching {
                                yasnoClient.resolveGroup(
                                    yasnoConfig.regionId,
                                    yasnoConfig.dsoId,
                                    selectedCity?.id,
                                    st.id,
                                    item.id
                                )
                            }.onSuccess { resolved ->
                                if (resolved != null) {
                                    selectedQueue = resolved.queueCode
                                } else {
                                    addressError = "Групу для адреси не знайдено"
                                }
                            }.onFailure {
                                addressError = "Не вдалося визначити групу"
                            }
                            addressLoading = false
                        }
                    }

                    if (addressLoading) {
                        Spacer(modifier = Modifier.height(8.dp))
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            CircularProgressIndicator(
                                modifier = Modifier.width(16.dp).height(16.dp),
                                strokeWidth = 2.dp,
                                color = Color(0xFF60A5FA)
                            )
                            Spacer(modifier = Modifier.width(8.dp))
                            Text("Пошук у YASNO...", color = Color(0xFF94A3B8), fontSize = 12.sp)
                        }
                    }

                    if (addressError != null) {
                        Spacer(modifier = Modifier.height(6.dp))
                        Text(addressError!!, color = Color(0xFFF87171), fontSize = 12.sp)
                    }

                    if (selectedStreet != null && selectedHouse != null) {
                        Spacer(modifier = Modifier.height(10.dp))
                        Box(
                            modifier = Modifier
                                .fillMaxWidth()
                                .clip(RoundedCornerShape(10.dp))
                                .background(Color(0xFF1E293B))
                                .padding(10.dp)
                        ) {
                            Text(
                                text = "Визначена група: ${selectedRegion.queueUnitSingular} $selectedQueue",
                                color = Color(0xFF86EFAC),
                                fontSize = 13.sp,
                                fontWeight = FontWeight.SemiBold
                            )
                        }
                        Spacer(modifier = Modifier.height(10.dp))
                        Text(
                            text = "Що показувати у віджеті:",
                            color = Color(0xFF94A3B8),
                            fontSize = 12.sp
                        )
                        Spacer(modifier = Modifier.height(6.dp))
                        FlowRow(
                            horizontalArrangement = Arrangement.spacedBy(6.dp),
                            verticalArrangement = Arrangement.spacedBy(6.dp)
                        ) {
                            SmallPill(
                                text = "Адреса + група",
                                selected = addressDisplayMode == CityAddressDisplayMode.ADDRESS_AND_GROUP,
                                onClick = { addressDisplayMode = CityAddressDisplayMode.ADDRESS_AND_GROUP }
                            )
                            SmallPill(
                                text = "Тільки група",
                                selected = addressDisplayMode == CityAddressDisplayMode.GROUP_ONLY,
                                onClick = { addressDisplayMode = CityAddressDisplayMode.GROUP_ONLY }
                            )
                            SmallPill(
                                text = "Тільки адреса",
                                selected = addressDisplayMode == CityAddressDisplayMode.ADDRESS_ONLY,
                                onClick = { addressDisplayMode = CityAddressDisplayMode.ADDRESS_ONLY }
                            )
                        }
                    }
                } else {
                    // Queue grid selector
                    Text(
                        text = "Оберіть ${selectedRegion.queueUnitSingular.lowercase()} (${selectedRegion.availableQueues.size}):",
                        color = Color(0xFF94A3B8),
                        fontSize = 12.sp
                    )
                    Spacer(modifier = Modifier.height(8.dp))
                    FlowRow(
                        horizontalArrangement = Arrangement.spacedBy(6.dp),
                        verticalArrangement = Arrangement.spacedBy(6.dp)
                    ) {
                        selectedRegion.availableQueues.forEach { q ->
                            SmallPill(
                                text = q,
                                selected = selectedQueue == q,
                                onClick = { selectedQueue = q }
                            )
                        }
                    }
                }

                Spacer(modifier = Modifier.height(18.dp))

                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.End
                ) {
                    TextButton(onClick = onDismiss) {
                        Text("Скасувати", color = Color(0xFF94A3B8))
                    }
                    Spacer(modifier = Modifier.width(8.dp))
                    Button(
                        enabled = canSave,
                        onClick = {
                            val profile = SavedLocationProfile(
                                id = initial?.id ?: UUID.randomUUID().toString(),
                                customLabel = customLabel.trim().ifBlank { null },
                                providerId = selectedRegion.id,
                                subQueue = selectedQueue,
                                cityId = if (useAddressMode) selectedCity?.id else null,
                                cityName = if (useAddressMode) selectedCity?.value else null,
                                streetId = if (useAddressMode) selectedStreet?.id else null,
                                streetName = if (useAddressMode) selectedStreet?.value else null,
                                houseId = if (useAddressMode) selectedHouse?.id else null,
                                houseName = if (useAddressMode) selectedHouse?.value else null,
                                isPrimary = initial?.isPrimary ?: false,
                                addressDisplayMode = addressDisplayMode
                            )
                            onSave(profile)
                        },
                        colors = ButtonDefaults.buttonColors(
                            containerColor = Color(0xFF2563EB),
                            contentColor = Color.White
                        )
                    ) {
                        Text("Зберегти")
                    }
                }
            }
        }
    }
}

@Composable
private fun SuggestionList(
    items: List<AddressLookupItem>,
    onSelect: (AddressLookupItem) -> Unit
) {
    if (items.isEmpty()) return
    Spacer(modifier = Modifier.height(4.dp))
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(10.dp))
            .background(Color(0xFF141820))
            .border(1.dp, Color(0xFF334155), RoundedCornerShape(10.dp))
    ) {
        items.forEach { item ->
            Text(
                text = item.value,
                color = Color(0xFFE2E8F0),
                fontSize = 13.sp,
                modifier = Modifier
                    .fillMaxWidth()
                    .clickable { onSelect(item) }
                    .padding(horizontal = 12.dp, vertical = 9.dp)
            )
        }
    }
}

@Composable
private fun RegionRowItem(
    region: RegionDefinition,
    selected: Boolean,
    onClick: () -> Unit
) {
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .background(if (selected) Color(0xFF1E3A5F) else Color.Transparent)
            .clickable(onClick = onClick)
            .padding(horizontal = 12.dp, vertical = 9.dp)
    ) {
        Text(
            text = region.displayName,
            color = Color(0xFFF8FAFC),
            fontSize = 13.sp,
            fontWeight = if (selected) FontWeight.Bold else FontWeight.Medium
        )
        Text(
            text = region.operatorName,
            color = Color(0xFF94A3B8),
            fontSize = 11.sp
        )
    }
}

@Composable
private fun SmallPill(
    text: String,
    selected: Boolean,
    onClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    Box(
        modifier = modifier
            .clip(RoundedCornerShape(10.dp))
            .background(if (selected) Color(0xFF2563EB) else Color(0xFF252A35))
            .border(
                width = 1.dp,
                color = if (selected) Color(0xFF60A5FA) else Color(0xFF334155),
                shape = RoundedCornerShape(10.dp)
            )
            .clickable(onClick = onClick)
            .padding(horizontal = 11.dp, vertical = 7.dp),
        contentAlignment = Alignment.Center
    ) {
        Text(
            text = text,
            color = if (selected) Color.White else Color(0xFFCBD5E1),
            fontSize = 12.sp,
            fontWeight = if (selected) FontWeight.SemiBold else FontWeight.Normal
        )
    }
}

@Composable
private fun darkFieldColors() = OutlinedTextFieldDefaults.colors(
    focusedTextColor = Color(0xFFF8FAFC),
    unfocusedTextColor = Color(0xFFE2E8F0),
    focusedBorderColor = Color(0xFF60A5FA),
    unfocusedBorderColor = Color(0xFF334155),
    focusedLabelColor = Color(0xFF93C5FD),
    unfocusedLabelColor = Color(0xFF94A3B8),
    cursorColor = Color(0xFF60A5FA)
)
