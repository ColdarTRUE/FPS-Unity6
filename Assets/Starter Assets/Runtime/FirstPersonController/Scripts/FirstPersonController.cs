using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
	[RequireComponent(typeof(CharacterController))]
#if ENABLE_INPUT_SYSTEM
	[RequireComponent(typeof(PlayerInput))]
#endif
	public class FirstPersonController : MonoBehaviour
	{
		[Header("Player")]
		[Tooltip("Move speed of the character in m/s")]
		public float MoveSpeed = 4.0f;
		[Tooltip("Sprint speed of the character in m/s")]
		public float SprintSpeed = 6.0f;
		[Tooltip("Rotation speed of the character")]
		public float RotationSpeed = 1.0f;
		[Tooltip("Acceleration and deceleration")]
		public float SpeedChangeRate = 10.0f;

		[Space(10)]
		[Tooltip("The height the player can jump")]
		public float JumpHeight = 1.2f;
		[Tooltip("The character uses its own gravity value. The engine default is -9.81f")]
		public float Gravity = -15.0f;

		[Space(10)]
		[Tooltip("Time required to pass before being able to jump again. Set to 0f to instantly jump again")]
		public float JumpTimeout = 0.1f;
		[Tooltip("Time required to pass before entering the fall state. Useful for walking down stairs")]
		public float FallTimeout = 0.15f;

		[Header("Player Grounded")]
		[Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
		public bool Grounded = true;
		[Tooltip("Useful for rough ground")]
		public float GroundedOffset = -0.14f;
		[Tooltip("The radius of the grounded check. Should match the radius of the CharacterController")]
		public float GroundedRadius = 0.5f;
		[Tooltip("What layers the character uses as ground")]
		public LayerMask GroundLayers;

		[Header("Cinemachine")]
		[Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
		public GameObject CinemachineCameraTarget;
		[Tooltip("How far in degrees can you move the camera up")]
		public float TopClamp = 90.0f;
		[Tooltip("How far in degrees can you move the camera down")]
		public float BottomClamp = -90.0f;

		// cinemachine
		private float _cinemachineTargetPitch;

		// proceduralny odrzut kamery (podbicie w górę i lekko na boki z płynnym powrotem i kompensacją myszą)
		private float _recoilPitchOffset;
		private float _recoilYawOffset;
		private float _recoilRecoverySpeed = 9f;

		// player
		private float _speed;
		private float _rotationVelocity;
		private float _verticalVelocity;
		private float _terminalVelocity = -53.0f;

		// timeout deltatime
		private float _jumpTimeoutDelta;
		private float _fallTimeoutDelta;

	
#if ENABLE_INPUT_SYSTEM
		private PlayerInput _playerInput;
#endif
		private CharacterController _controller;
		private StarterAssetsInputs _input;
		private GameObject _mainCamera;

		private const float _threshold = 0.0000001f;

		private bool IsCurrentDeviceMouse
		{
			get
			{
				#if ENABLE_INPUT_SYSTEM
				return _playerInput.currentControlScheme == "KeyboardMouse";
				#else
				return false;
				#endif
			}
		}

		private void Awake()
		{
			// get a reference to our main camera
			if (_mainCamera == null)
			{
				_mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
			}
		}

		private void Start()
		{
			_controller = GetComponent<CharacterController>();
			_input = GetComponent<StarterAssetsInputs>();
#if ENABLE_INPUT_SYSTEM
			_playerInput = GetComponent<PlayerInput>();
#else
			Debug.LogError( "Starter Assets package is missing dependencies. Please use Tools/Starter Assets/Reinstall Dependencies to fix it");
#endif

			// reset our timeouts on start
			_jumpTimeoutDelta = JumpTimeout;
			_fallTimeoutDelta = FallTimeout;
		}

		private void Update()
		{
			JumpAndGravity();
			GroundedCheck();
			Move();
		}

		private void LateUpdate()
		{
			CameraRotation();
		}

		private void GroundedCheck()
		{
			// Podczas wznoszenia w locie nigdy nie uznajemy gracza za uziemionego (blokada wielokrotnego skoku przy ścianie)
			if (_verticalVelocity > 0.5f)
			{
				Grounded = false;
				return;
			}

			// 1. Precyzyjny SphereCast w dół (mniejszy promień niż kapsuła + odrzucenie overlapów distance <= 0 przy ścianie!)
			float castRadius = _controller != null ? Mathf.Min(GroundedRadius, _controller.radius * 0.72f) : GroundedRadius * 0.75f;
			Vector3 castOrigin = transform.position + Vector3.up * (castRadius + 0.14f);
			float castDistance = 0.22f + Mathf.Max(0f, GroundedOffset);

			bool foundValidFloor = false;
			RaycastHit[] hits = Physics.SphereCastAll(castOrigin, castRadius, Vector3.down, castDistance, GroundLayers, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < hits.Length; i++)
			{
				if (hits[i].distance <= 0.0001f)
					continue; // Ignoruj overlap z boczną ścianą (Unity zwraca wtedy fałszywe normal = Vector3.up!)

				Collider col = hits[i].collider;
				if (col == null || col.transform.IsChildOf(transform) || col.transform == transform)
					continue;

				if (hits[i].normal.y >= 0.65f)
				{
					foundValidFloor = true;
					break;
				}
			}

			// 2. Fallback: centralny Raycast prosto w dół pod stopy (dla idealnie płaskiego podłoża / schodów)
			if (!foundValidFloor)
			{
				Vector3 rayOrigin = transform.position + Vector3.up * 0.12f;
				RaycastHit[] rayHits = Physics.RaycastAll(rayOrigin, Vector3.down, 0.22f + Mathf.Max(0f, GroundedOffset), GroundLayers, QueryTriggerInteraction.Ignore);
				for (int i = 0; i < rayHits.Length; i++)
				{
					Collider col = rayHits[i].collider;
					if (col == null || col.transform.IsChildOf(transform) || col.transform == transform)
						continue;
					if (rayHits[i].normal.y >= 0.65f)
					{
						foundValidFloor = true;
						break;
					}
				}
			}

			Grounded = foundValidFloor;
		}

		public void AddCameraRecoil(float pitchUpDegrees, float yawDegrees, float maxPitchClimb = 12f, float recoverySpeed = 9f)
		{
			_recoilRecoverySpeed = Mathf.Max(2f, recoverySpeed);
			_recoilPitchOffset = Mathf.Clamp(_recoilPitchOffset - Mathf.Abs(pitchUpDegrees), -Mathf.Abs(maxPitchClimb), 0f);
			_recoilYawOffset = Mathf.Clamp(_recoilYawOffset + yawDegrees, -6f, 6f);
		}

		private void CameraRotation()
		{
			bool hasLookInput = _input.look.sqrMagnitude >= _threshold;

			// if there is an input
			if (hasLookInput)
			{
				//Don't multiply mouse input by Time.deltaTime
				float deltaTimeMultiplier = _input.lookFromTouch ? Time.deltaTime : 1.0f;
				float pitchDelta = _input.look.y * RotationSpeed * deltaTimeMultiplier;

				// Kompensacja odrzutu myszą: ściąganie celownika w dół najpierw redukuje zgromadzony podrzut,
				// dzięki czemu po puszczeniu spustu kamera nie opada poniżej wycelowanego punktu.
				if (pitchDelta > 0f && _recoilPitchOffset < 0f)
				{
					float compensated = Mathf.Min(pitchDelta, -_recoilPitchOffset);
					_recoilPitchOffset += compensated;
					pitchDelta -= compensated;
				}

				_cinemachineTargetPitch += pitchDelta;
				_rotationVelocity = _input.look.x * RotationSpeed * deltaTimeMultiplier;

				// clamp our pitch rotation
				_cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

				// rotate the player left and right
				transform.Rotate(Vector3.up * _rotationVelocity);
			}

			// Płynny powrót odrzutu kamery do zera
			bool hasActiveRecoil = Mathf.Abs(_recoilPitchOffset) > 0.0005f || Mathf.Abs(_recoilYawOffset) > 0.0005f;
			if (hasActiveRecoil)
			{
				float dt = Time.deltaTime;
				_recoilPitchOffset = Mathf.Lerp(_recoilPitchOffset, 0f, dt * _recoilRecoverySpeed);
				_recoilYawOffset = Mathf.Lerp(_recoilYawOffset, 0f, dt * (_recoilRecoverySpeed * 1.15f));

				if (Mathf.Abs(_recoilPitchOffset) <= 0.0005f) _recoilPitchOffset = 0f;
				if (Mathf.Abs(_recoilYawOffset) <= 0.0005f) _recoilYawOffset = 0f;
			}

			if (hasLookInput || hasActiveRecoil)
			{
				float finalPitch = ClampAngle(_cinemachineTargetPitch + _recoilPitchOffset, BottomClamp, TopClamp);
				CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(finalPitch, _recoilYawOffset, 0.0f);
			}
		}

		private void Move()
		{
			// Blokada sprintu do tyłu: sprint działa wyłącznie przy ruchu do przodu (_input.move.y > 0.1f)
			bool canSprint = _input.sprint && _input.move.y > 0.1f;
			float walkSpeed = _input.move.y < -0.1f ? MoveSpeed * 0.82f : MoveSpeed;
			float targetSpeed = canSprint ? SprintSpeed : walkSpeed;

			// a simplistic acceleration and deceleration designed to be easy to remove, replace, or iterate upon

			// note: Vector2's == operator uses approximation so is not floating point error prone, and is cheaper than magnitude
			// if there is no input, set the target speed to 0
			if (_input.move == Vector2.zero) targetSpeed = 0.0f;

			// a reference to the players current horizontal velocity (clamped to prevent external collision/depenetration launch spikes)
			float maxAllowedSpeed = Mathf.Max(MoveSpeed, SprintSpeed);
			float currentHorizontalSpeed = Mathf.Min(new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude, maxAllowedSpeed);

			float speedOffset = 0.1f;
			float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

			// accelerate or decelerate to target speed
			if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
			{
				// creates curved result rather than a linear one giving a more organic speed change
				// note T in Lerp is clamped, so we don't need to clamp our speed
				_speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);

				// round speed to 3 decimal places
				_speed = Mathf.Round(_speed * 1000f) / 1000f;
			}
			else
			{
				_speed = targetSpeed;
			}

			// normalise input direction
			Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

			// note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
			// if there is a move input rotate player when the player is moving
			if (_input.move != Vector2.zero)
			{
				// move
				inputDirection = transform.right * _input.move.x + transform.forward * _input.move.y;
			}

			// move the player
			_controller.Move(inputDirection.normalized * (_speed * Time.deltaTime) + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
		}

		private void JumpAndGravity()
		{
			if (Grounded)
			{
				// reset the fall timeout timer
				_fallTimeoutDelta = FallTimeout;

				// stop our velocity dropping infinitely when grounded
				if (_verticalVelocity < 0.0f)
				{
					_verticalVelocity = -2f;
				}

				// Jump
				if (_input.jump && _jumpTimeoutDelta <= 0.0f)
				{
					// the square root of H * -2 * G = how much velocity needed to reach desired height
					_verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);
					_input.jump = false;
					_jumpTimeoutDelta = Mathf.Max(JumpTimeout, 0.18f);
					Grounded = false;
				}

				// jump timeout
				if (_jumpTimeoutDelta >= 0.0f)
				{
					_jumpTimeoutDelta -= Time.deltaTime;
				}
			}
			else
			{
				// reset the jump timeout timer
				_jumpTimeoutDelta = JumpTimeout;

				// fall timeout
				if (_fallTimeoutDelta >= 0.0f)
				{
					_fallTimeoutDelta -= Time.deltaTime;
				}

				// if we are not grounded, do not jump
				_input.jump = false;
			}

			// apply gravity over time if above terminal (multiply by delta time twice to linearly speed up over time)
			if (_verticalVelocity > _terminalVelocity)
			{
				_verticalVelocity += Gravity * Time.deltaTime;
			}
		}

		private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
		{
			if (lfAngle < -360f) lfAngle += 360f;
			if (lfAngle > 360f) lfAngle -= 360f;
			return Mathf.Clamp(lfAngle, lfMin, lfMax);
		}

		private void OnDrawGizmosSelected()
		{
			Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
			Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

			if (Grounded) Gizmos.color = transparentGreen;
			else Gizmos.color = transparentRed;

			// when selected, draw a gizmo in the position of, and matching radius of, the grounded collider
			Gizmos.DrawSphere(new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z), GroundedRadius);
		}
	}
}